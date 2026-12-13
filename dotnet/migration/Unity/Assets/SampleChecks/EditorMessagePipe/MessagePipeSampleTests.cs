// Runs the NOPE with MessagePipe sample (#88), compiled only when MessagePipe and NOPE_UNITASK are present.
// With latencyMilliseconds == 0, every request completes synchronously so EditMode tests need no player loop.
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using MessagePipe;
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
            var provider = OrderPipelineSetup.BuildProvider(latencyMilliseconds: 0);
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
            var provider = OrderPipelineSetup.BuildProvider(latencyMilliseconds: 0);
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
            var provider = OrderPipelineSetup.BuildProvider(latencyMilliseconds: 60000);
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
                    "Result.Of's error handler rethrows OperationCanceledException (#106)");
            }

            Assert.That(feed, Is.Empty, "a canceled request must not publish OrderError.GatewayError");
        }
    }
}
