# NOPE with MessagePipe

Using `Result<T, E>` directly with MessagePipe without any adapter assembly:

- **Async request handler (`PlaceOrderHandler`):** implements `IAsyncRequestHandler<PlaceOrderRequest, Result<OrderReceipt, OrderError>>`, validates stock with `static` lambdas and state, confirms asynchronously with the `CancellationToken` passed as state, and publishes every outcome over `IPublisher<Result<OrderReceipt, OrderError>>`.
- **Subscriber (`OrderFeedSubscriber`):** implements `IMessageHandler<Result<OrderReceipt, OrderError>>` and consumes published results with `Match` (no closure per delivery).
- **Cancellation kept apart from failure:** `Result.Of` catches every exception, including `OperationCanceledException`. The error handler in `PlaceOrderHandler` rethrows `OperationCanceledException`, so canceling a request cancels the `UniTask` rather than turning it into `OrderError.GatewayError` (#106 plans this as an opt-in).
- **Standalone setup (`OrderPipelineSetup`):** wires the handler and broker with MessagePipe's `BuiltinContainerBuilder`, so this sample does not require VContainer.

To run it, add `MessagePipeSample` to a GameObject and enter Play Mode. It sends four order requests (filled, out of stock, gateway error and invalid quantity) and logs both the subscriber feed and each request response.

## What it needs

- NOPE (`com.kwanjoong.nope`) with the async state-passing overloads (new in 1.8.0; import the sample from the NOPE version you use).
- UniTask (`com.cysharp.unitask`) and the scripting define `NOPE_UNITASK` (*Project Settings > Player > Scripting Define Symbols*).
- [MessagePipe](https://github.com/Cysharp/MessagePipe) (`com.cysharp.messagepipe`).

The assembly definition sets `NOPE_INSTALLED` from `com.kwanjoong.nope` and `MESSAGEPIPE_INSTALLED` from `com.cysharp.messagepipe` (*Version Defines*), and compiles only when `NOPE_INSTALLED`, `NOPE_UNITASK` and `MESSAGEPIPE_INSTALLED` are all set (*Define Constraints*). Imported into a project without MessagePipe or without `NOPE_UNITASK`, the sample compiles to nothing instead of breaking the build.
