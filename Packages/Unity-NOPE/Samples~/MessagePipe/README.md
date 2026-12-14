# NOPE with MessagePipe

Using `Result<T, E>` directly with MessagePipe without any adapter assembly:

- **Async request handler (`PlaceOrderHandler`):** implements `IAsyncRequestHandler<PlaceOrderRequest, Result<OrderReceipt, OrderError>>`, validates stock with `static` lambdas and state, confirms through `IOrderGateway` with the `CancellationToken` passed as state, takes the stock only after that await with `OrderInventory.TryTake` (which checks it again, so overlapping orders cannot oversell), and publishes every outcome over `IPublisher<Result<OrderReceipt, OrderError>>`.
- **Subscriber (`OrderFeedSubscriber`):** implements `IMessageHandler<Result<OrderReceipt, OrderError>>` and consumes published results with `Match` (no closure per delivery).
- **Cancellation kept apart from failure:** without a policy, `Result.Of` catches every exception, including `OperationCanceledException`. `PlaceOrderHandler` passes `CatchPolicy.PropagateCancellation`, so canceling a request cancels the `UniTask` rather than turning it into `OrderError.GatewayError`, and the error handler does not run for it.
- **Standalone setup (`OrderPipelineSetup`):** wires the handler and broker with MessagePipe's `BuiltinContainerBuilder`, so this sample does not require VContainer.

To run it, add `MessagePipeSample` to a GameObject and enter Play Mode. It sends four order requests (filled, out of stock, gateway error and invalid quantity) and logs both the subscriber feed and each request response.

## What it needs

- NOPE (`com.kwanjoong.nope`) with the async state-passing overloads (new in 1.8.0) and `CatchPolicy` (new in the release after it). Import the sample from the NOPE version you use.
- UniTask (`com.cysharp.unitask`) and the scripting define `NOPE_UNITASK` (*Project Settings > Player > Scripting Define Symbols*).
- [MessagePipe](https://github.com/Cysharp/MessagePipe) 1.3.0 or newer (`com.cysharp.messagepipe`), the first version with `BuiltinContainerBuilder`.

The assembly definition sets `NOPE_INSTALLED` from `com.kwanjoong.nope` and `NOPE_SAMPLES_MESSAGEPIPE` from `com.cysharp.messagepipe` 1.3.0 or newer (*Version Defines*), and compiles only when `NOPE_INSTALLED`, `NOPE_UNITASK` and `NOPE_SAMPLES_MESSAGEPIPE` are all set (*Define Constraints*). Imported into a project without MessagePipe 1.3.0+ or without `NOPE_UNITASK`, the sample compiles to nothing instead of breaking the build.
