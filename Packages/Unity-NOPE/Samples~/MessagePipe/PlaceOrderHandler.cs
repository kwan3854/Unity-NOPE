// A MessagePipe async request handler that returns UniTask<Result<OrderReceipt, OrderError>> and publishes every
// outcome to IPublisher<Result<OrderReceipt, OrderError>>.
// - Validation and stock updates use static lambdas with explicit state (no closure allocations).
// - Cancellation stays apart from failure: Result.Of catches every exception, so the error handler rethrows
//   OperationCanceledException rather than turning a canceled request into OrderError.GatewayError (#106).
using System;
using System.Collections.Generic;
using System.Runtime.ExceptionServices;
using System.Threading;
using Cysharp.Threading.Tasks;
using MessagePipe;
using NOPE.Runtime.Core.Maybe;
using NOPE.Runtime.Core.Result;

namespace NOPE.Samples.MessagePipe
{
    public sealed class OrderInventory
    {
        private readonly Dictionary<string, int> _stock = new Dictionary<string, int>
        {
            ["potion"] = 3,
            ["elixir"] = 1,
            ["broken"] = 5,
        };

        public Maybe<int> StockOf(string itemId) => _stock.TryFind(itemId);

        public void SetStock(string itemId, int remaining) => _stock[itemId] = remaining;
    }

    public sealed class SimulatedOrderGateway
    {
        /// <summary>Set to 0 for instant completion in tests; positive values simulate network latency.</summary>
        public int LatencyMilliseconds { get; set; } = 250;

        public async UniTask<OrderReceipt> ConfirmAsync(
            string itemId, int quantity, int remainingStock, CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested();
            if (itemId == "broken")
                throw new InvalidOperationException("gateway rejected item '" + itemId + "'");
            if (LatencyMilliseconds > 0)
                await UniTask.Delay(LatencyMilliseconds, cancellationToken: ct);
            return new OrderReceipt(itemId, quantity, remainingStock);
        }
    }

    public sealed class PlaceOrderHandler
        : IAsyncRequestHandler<PlaceOrderRequest, Result<OrderReceipt, OrderError>>
    {
        private readonly OrderInventory _inventory;
        private readonly SimulatedOrderGateway _gateway;
        private readonly IPublisher<Result<OrderReceipt, OrderError>> _outcomes;

        public PlaceOrderHandler(
            OrderInventory inventory,
            SimulatedOrderGateway gateway,
            IPublisher<Result<OrderReceipt, OrderError>> outcomes)
        {
            _inventory = inventory;
            _gateway = gateway;
            _outcomes = outcomes;
        }

        public UniTask<Result<OrderReceipt, OrderError>> InvokeAsync(
            PlaceOrderRequest request, CancellationToken cancellationToken = default)
        {
            return Result.SuccessIf(request.Quantity > 0, request, OrderError.InvalidQuantity)
                .Bind(_inventory, static (req, inv) =>
                    inv.StockOf(req.ItemId)
                        .ToResult(OrderError.UnknownItem)
                        .Ensure(req.Quantity, static (stock, qty) => stock >= qty, OrderError.OutOfStock)
                        .Map(req, static (stock, r) => (Request: r, RemainingStock: stock - r.Quantity)))
                // Pass handler and token as a tuple state so the static lambda allocates no closure.
                .Bind((this, cancellationToken), static (order, s) =>
                    s.Item1.ConfirmAsync(order.Request, order.RemainingStock, s.cancellationToken))
                .Tap(_inventory, static (receipt, inv) => inv.SetStock(receipt.ItemId, receipt.RemainingStock))
                // Publish both success and failure outcomes over MessagePipe without a closure.
                .Match(_outcomes,
                    static (receipt, publisher) =>
                    {
                        var ok = Result<OrderReceipt, OrderError>.Success(receipt);
                        publisher.Publish(ok);
                        return ok;
                    },
                    static (error, publisher) =>
                    {
                        var err = Result<OrderReceipt, OrderError>.Failure(error);
                        publisher.Publish(err);
                        return err;
                    });
        }

        private UniTask<Result<OrderReceipt, OrderError>> ConfirmAsync(
            PlaceOrderRequest request, int remainingStock, CancellationToken ct)
        {
            // Result.Of has no state overload; this lambda runs only when validation passed and a gateway call starts.
            return Result.Of(
                () => _gateway.ConfirmAsync(request.ItemId, request.Quantity, remainingStock, ct),
                static ex =>
                {
                    // Keep cancellation apart from domain failure: rethrow so the UniTask cancels instead of
                    // returning OrderError.GatewayError (#106 plans this as an opt-in).
                    if (ex is OperationCanceledException)
                        ExceptionDispatchInfo.Capture(ex).Throw();
                    return OrderError.GatewayError;
                });
        }
    }
}
