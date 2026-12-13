// Subscribes to published Result<OrderReceipt, OrderError> messages and handles each with Match.
// Implementing IMessageHandler<T> avoids per-subscription delegate closures, and BuiltinContainerBuilder wires
// MessagePipe without requiring VContainer.
using System;
using MessagePipe;
using NOPE.Runtime.Core.Result;

namespace NOPE.Samples.MessagePipe
{
    public sealed class OrderFeedSubscriber : IMessageHandler<Result<OrderReceipt, OrderError>>, IDisposable
    {
        private readonly Action<string> _onLine;
        private readonly IDisposable _subscription;

        public OrderFeedSubscriber(ISubscriber<Result<OrderReceipt, OrderError>> subscriber, Action<string> onLine)
        {
            _onLine = onLine;
            _subscription = subscriber.Subscribe(this);
        }

        public void Handle(Result<OrderReceipt, OrderError> message)
        {
            _onLine(Describe(message));
        }

        public static string Describe(Result<OrderReceipt, OrderError> outcome)
        {
            return outcome.Match(
                static receipt => "Order filled: " + receipt.Quantity + "x " + receipt.ItemId
                                  + " (" + receipt.RemainingStock + " left)",
                static error => "Order rejected: " + error);
        }

        public void Dispose() => _subscription.Dispose();
    }

    public static class OrderPipelineSetup
    {
        /// <summary>
        /// Builds a standalone MessagePipe service provider for this sample (no VContainer dependency required).
        /// </summary>
        public static IServiceProvider BuildProvider(int latencyMilliseconds)
        {
            var builder = new BuiltinContainerBuilder();
            builder.AddMessagePipe();
            builder.AddMessageBroker<Result<OrderReceipt, OrderError>>();
            builder.AddAsyncRequestHandler<PlaceOrderRequest, Result<OrderReceipt, OrderError>, PlaceOrderHandler>();
            builder.AddSingleton(new OrderInventory());
            builder.AddSingleton(new SimulatedOrderGateway { LatencyMilliseconds = latencyMilliseconds });

            return builder.BuildServiceProvider();
        }
    }
}
