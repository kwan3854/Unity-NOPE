// Runs the NOPE with MessagePipe sample (#88), compiled only when MessagePipe 1.3.0+ and NOPE_UNITASK are present.
// A gateway with no latency, or one the test holds, needs no player loop: every request completes synchronously.
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Cysharp.Threading.Tasks;
using MessagePipe;
using NOPE.Runtime.Core.Maybe;
using NOPE.Runtime.Core.Result;
using NOPE.Samples.MessagePipe;
using NUnit.Framework;

namespace NOPE.Migration.SampleChecks
{
    public sealed class MessagePipeSampleTests
    {
        [Test]
        public void ValidOrder_Succeeds_UpdatesStock_AndPublishesToSubscriber()
        {
            var provider = OrderPipelineSetup.BuildProvider(new SimulatedOrderGateway(0));
            var subscriber = provider.GetRequiredService<ISubscriber<Result<OrderReceipt, OrderError>>>();
            var handler = provider.GetRequiredService<
                IAsyncRequestHandler<PlaceOrderRequest, Result<OrderReceipt, OrderError>>>();
            var feed = new List<string>();

            using (new OrderFeedSubscriber(subscriber, feed.Add))
            {
                var task = handler.InvokeAsync(new PlaceOrderRequest("potion", 2), CancellationToken.None);
                Assert.That(task.Status, Is.EqualTo(UniTaskStatus.Succeeded));
                var outcome = task.GetAwaiter().GetResult();
                Assert.That(outcome.IsSuccess, Is.True);
                Assert.That(outcome.Value.RemainingStock, Is.EqualTo(1));
            }

            Assert.That(feed, Is.EqualTo(new[] { "Order filled: 2x potion (1 left)" }));
        }

        [Test]
        public void DomainAndGatewayFailures_ReturnTypedErrors_AndPublishRejections()
        {
            var provider = OrderPipelineSetup.BuildProvider(new SimulatedOrderGateway(0));
            var subscriber = provider.GetRequiredService<ISubscriber<Result<OrderReceipt, OrderError>>>();
            var handler = provider.GetRequiredService<
                IAsyncRequestHandler<PlaceOrderRequest, Result<OrderReceipt, OrderError>>>();
            var feed = new List<string>();

            using (new OrderFeedSubscriber(subscriber, feed.Add))
            {
                var invalid = handler.InvokeAsync(new PlaceOrderRequest("potion", 0), CancellationToken.None).GetAwaiter().GetResult();
                var unknown = handler.InvokeAsync(new PlaceOrderRequest("missing", 1), CancellationToken.None).GetAwaiter().GetResult();
                var outOfStock = handler.InvokeAsync(new PlaceOrderRequest("potion", 9), CancellationToken.None).GetAwaiter().GetResult();
                var gateway = handler.InvokeAsync(new PlaceOrderRequest("broken", 1), CancellationToken.None).GetAwaiter().GetResult();

                Assert.That(invalid.Error, Is.EqualTo(OrderError.InvalidQuantity));
                Assert.That(unknown.Error, Is.EqualTo(OrderError.UnknownItem));
                Assert.That(outOfStock.Error, Is.EqualTo(OrderError.OutOfStock));
                Assert.That(gateway.Error, Is.EqualTo(OrderError.GatewayError));
            }

            Assert.That(feed, Is.EqualTo(new[]
            {
                "Order rejected: InvalidQuantity",
                "Order rejected: UnknownItem",
                "Order rejected: OutOfStock",
                "Order rejected: GatewayError",
            }));
        }

        [Test]
        public void CanceledRequest_CancelsTheUniTask_AndPublishesNoFailure()
        {
            var provider = OrderPipelineSetup.BuildProvider(new SimulatedOrderGateway(60000));
            var subscriber = provider.GetRequiredService<ISubscriber<Result<OrderReceipt, OrderError>>>();
            var handler = provider.GetRequiredService<
                IAsyncRequestHandler<PlaceOrderRequest, Result<OrderReceipt, OrderError>>>();
            var feed = new List<string>();

            using var cts = new CancellationTokenSource();
            cts.Cancel();
            using (new OrderFeedSubscriber(subscriber, feed.Add))
            {
                var task = handler.InvokeAsync(new PlaceOrderRequest("potion", 1), cts.Token);
                Assert.That(task.Status, Is.EqualTo(UniTaskStatus.Canceled),
                    "Result.Of with CatchPolicy.PropagateCancellation lets the cancellation leave");
            }

            Assert.That(feed, Is.Empty, "a canceled request must not publish OrderError.GatewayError");
        }

        [Test]
        public void OverlappingOrders_NeverSellMoreThanTheStock()
        {
            var gateway = new HeldGateway();
            var provider = OrderPipelineSetup.BuildProvider(gateway);
            var inventory = provider.GetRequiredService<OrderInventory>();
            var subscriber = provider.GetRequiredService<ISubscriber<Result<OrderReceipt, OrderError>>>();
            var handler = provider.GetRequiredService<
                IAsyncRequestHandler<PlaceOrderRequest, Result<OrderReceipt, OrderError>>>();
            var feed = new List<string>();

            using (new OrderFeedSubscriber(subscriber, feed.Add))
            {
                // 3 potions: both orders pass the first check, then wait for the gateway at the same time.
                var first = handler.InvokeAsync(new PlaceOrderRequest("potion", 2), CancellationToken.None);
                var second = handler.InvokeAsync(new PlaceOrderRequest("potion", 2), CancellationToken.None);
                Assert.That(first.Status, Is.EqualTo(UniTaskStatus.Pending));
                Assert.That(second.Status, Is.EqualTo(UniTaskStatus.Pending));

                gateway.ConfirmAll();

                var outcomes = new[] { first.GetAwaiter().GetResult(), second.GetAwaiter().GetResult() };
                var sold = outcomes.Where(o => o.IsSuccess).Sum(o => o.Value.Quantity);
                Assert.That(sold, Is.LessThanOrEqualTo(3), "units sold");
                Assert.That(sold, Is.EqualTo(2), "units sold");
                Assert.That(inventory.StockOf("potion").GetValueOrDefault(-1), Is.EqualTo(3 - sold), "units left");
            }

            Assert.That(feed, Is.EqualTo(new[] { "Order filled: 2x potion (1 left)", "Order rejected: OutOfStock" }));
        }

        /// <summary>Holds every confirmation until <see cref="ConfirmAll"/>, so two orders can wait together.</summary>
        private sealed class HeldGateway : IOrderGateway
        {
            private readonly List<(UniTaskCompletionSource<PlaceOrderRequest> source, PlaceOrderRequest order)> _held =
                new List<(UniTaskCompletionSource<PlaceOrderRequest> source, PlaceOrderRequest order)>();

            public UniTask<PlaceOrderRequest> ConfirmAsync(PlaceOrderRequest order, CancellationToken ct)
            {
                var source = new UniTaskCompletionSource<PlaceOrderRequest>();
                _held.Add((source, order));
                return source.Task;
            }

            public void ConfirmAll()
            {
                foreach (var (source, order) in _held)
                    source.TrySetResult(order);
            }
        }
    }
}
