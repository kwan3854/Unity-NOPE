// Request, response and error types carried over MessagePipe. Because MessagePipe is generic, Result<T, E> works
// directly as both a request response and a published message payload without any adapter assembly.
namespace NOPE.Samples.MessagePipe
{
    public enum OrderError
    {
        InvalidQuantity,
        UnknownItem,
        OutOfStock,
        GatewayError,
    }

    public readonly struct PlaceOrderRequest
    {
        public PlaceOrderRequest(string itemId, int quantity)
        {
            ItemId = itemId;
            Quantity = quantity;
        }

        public string ItemId { get; }
        public int Quantity { get; }
    }

    public readonly struct OrderReceipt
    {
        public OrderReceipt(string itemId, int quantity, int remainingStock)
        {
            ItemId = itemId;
            Quantity = quantity;
            RemainingStock = remainingStock;
        }

        public string ItemId { get; }
        public int Quantity { get; }
        public int RemainingStock { get; }
    }
}
