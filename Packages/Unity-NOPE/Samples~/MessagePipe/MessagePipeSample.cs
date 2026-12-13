using Cysharp.Threading.Tasks;
using MessagePipe;
using NOPE.Runtime.Core.Result;
using UnityEngine;

namespace NOPE.Samples.MessagePipe
{
    /// <summary>
    /// Add this component to a GameObject and enter Play Mode. Sends four order requests through MessagePipe's
    /// <see cref="IAsyncRequestHandler{TRequest,TResponse}"/> and logs each published <see cref="Result{T,E}"/>
    /// through <see cref="OrderFeedSubscriber"/>. Destroying the object cancels an in-flight request via
    /// <c>destroyCancellationToken</c> instead of producing <see cref="OrderError.GatewayError"/>.
    /// </summary>
    public sealed class MessagePipeSample : MonoBehaviour
    {
        [SerializeField] private int latencyMilliseconds = 250;

        private async UniTaskVoid Start()
        {
            var provider = OrderPipelineSetup.BuildProvider(new SimulatedOrderGateway(latencyMilliseconds));
            var subscriber = provider.GetRequiredService<ISubscriber<Result<OrderReceipt, OrderError>>>();
            var handler = provider.GetRequiredService<
                IAsyncRequestHandler<PlaceOrderRequest, Result<OrderReceipt, OrderError>>>();

            using (new OrderFeedSubscriber(subscriber, line => Debug.Log(line, this)))
            {
                var requests = new[]
                {
                    new PlaceOrderRequest("potion", 2), // Order filled: 2x potion (1 left)
                    new PlaceOrderRequest("potion", 5), // Order rejected: OutOfStock
                    new PlaceOrderRequest("broken", 1), // Order rejected: GatewayError
                    new PlaceOrderRequest("potion", 0), // Order rejected: InvalidQuantity
                };

                foreach (var request in requests)
                {
                    var outcome = await handler.InvokeAsync(request, destroyCancellationToken);
                    Debug.Log("Response: " + OrderFeedSubscriber.Describe(outcome), this);
                }
            }
        }
    }
}
