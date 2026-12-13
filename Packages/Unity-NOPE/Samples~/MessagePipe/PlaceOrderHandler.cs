// A MessagePipe async request handler that returns UniTask<Result<OrderReceipt, OrderError>> and publishes every
// outcome to IPublisher<Result<OrderReceipt, OrderError>>.
// - Validation and the stock update use static lambdas with explicit state (no closure allocations).
// - The stock is taken after the gateway's await and checked again when it is taken, so two overlapping orders
//   cannot sell the same units.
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

        /// <summary>The stock of the item, when it has at least <paramref name="quantity"/>.</summary>
        public Result<int, OrderError> CanTake(string itemId, int quantity) =>
            StockOf(itemId)
                .ToResult(OrderError.UnknownItem)
                .Ensure(quantity, static (stock, qty) => stock >= qty, OrderError.OutOfStock);

        /// <summary>
        /// Checks the stock and takes <paramref name="quantity"/> in one synchronous step, so no other order can take
        /// the same units in between. Returns what is left.
        /// </summary>
        public Result<int, OrderError> TryTake(string itemId, int quantity) =>
            CanTake(itemId, quantity)
                .Map(quantity, static (stock, qty) => stock - qty)
                .Tap((stock: _stock, itemId), static (left, s) => s.stock[s.itemId] = left);
    }

    /// <summary>The server that confirms an order. The sample simulates it; a test can hold its answer.</summary>
    public interface IOrderGateway
    {
        UniTask<PlaceOrderRequest> ConfirmAsync(PlaceOrderRequest order, CancellationToken ct);
    }

    public sealed class SimulatedOrderGateway : IOrderGateway
    {
        private readonly int _latencyMilliseconds;

        /// <param name="latencyMilliseconds">0 completes at once; more simulates the network.</param>
        public SimulatedOrderGateway(int latencyMilliseconds) => _latencyMilliseconds = latencyMilliseconds;

        public async UniTask<PlaceOrderRequest> ConfirmAsync(PlaceOrderRequest order, CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested();
            if (order.ItemId == "broken")
                throw new InvalidOperationException("gateway rejected item '" + order.ItemId + "'");
            if (_latencyMilliseconds > 0)
                await UniTask.Delay(_latencyMilliseconds, cancellationToken: ct);
            return order;
        }
    }

    public sealed class PlaceOrderHandler
        : IAsyncRequestHandler<PlaceOrderRequest, Result<OrderReceipt, OrderError>>
    {
        private readonly OrderInventory _inventory;
        private readonly IOrderGateway _gateway;
        private readonly IPublisher<Result<OrderReceipt, OrderError>> _outcomes;

        public PlaceOrderHandler(
            OrderInventory inventory,
            IOrderGateway gateway,
            IPublisher<Result<OrderReceipt, OrderError>> outcomes)
        {
            _inventory = inventory;
            _gateway = gateway;
            _outcomes = outcomes;
        }

        public async UniTask<Result<OrderReceipt, OrderError>> InvokeAsync(
            PlaceOrderRequest request, CancellationToken cancellationToken = default)
        {
            var outcome = await Result.SuccessIf(request.Quantity > 0, request, OrderError.InvalidQuantity)
                // Reject what the stock cannot cover now, without calling the gateway.
                .Check(_inventory, static (req, inv) => inv.CanTake(req.ItemId, req.Quantity))
                // The handler and the token go in as one tuple, so the lambda captures nothing.
                .Bind((handler: this, ct: cancellationToken), static (req, s) => s.handler.ConfirmAsync(req, s.ct))
                // Take the stock only now, checking it again: another order may have taken it during the await.
                .Bind(_inventory, static (req, inv) => inv.TryTake(req.ItemId, req.Quantity)
                    .Map(req, static (left, r) => new OrderReceipt(r.ItemId, r.Quantity, left)));

            // Every outcome, success or failure, goes to the subscribers.
            _outcomes.Publish(outcome);
            return outcome;
        }

        private UniTask<Result<PlaceOrderRequest, OrderError>> ConfirmAsync(PlaceOrderRequest request, CancellationToken ct)
        {
            // Result.Of has no state overload, so this lambda captures; it runs once per gateway call.
            return Result.Of(() => _gateway.ConfirmAsync(request, ct), static ex =>
            {
                // A cancellation is not a failure: rethrow it, so that it cancels the request instead of becoming
                // OrderError.GatewayError (#106 plans this as an opt-in).
                if (ex is OperationCanceledException)
                    ExceptionDispatchInfo.Capture(ex).Throw();
                return OrderError.GatewayError;
            });
        }
    }
}
