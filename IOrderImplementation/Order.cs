namespace IOrderImplementation;

public class Order : IOrder
{
    private readonly IOrderService _orderService;
    private readonly decimal _threshold;

    private readonly Lock _lock = new();
    private bool _orderPlacedOrErrored = false; //flag to ensure only one order is placed

    public event PlacedEventHandler Placed;
    public event ErroredEventHandler Errored;

    public Order(IOrderService orderService, decimal threshold)
    {
        _orderService = orderService;
        _threshold = threshold;
    }

    public void RespondToTick(string code, decimal price)
    {
        if (_orderPlacedOrErrored == true)
        {
            // order has already been placed or errored
            return;
        }

        if (price < _threshold)
        {
            var shouldBuy = false;

            //lock is ONLY around the comparison
            //putting it around the actual order execution could cause a bottleneck
            // if orderservice is slow
            lock (_lock)
            {
                if (_orderPlacedOrErrored == false)
                {
                    _orderPlacedOrErrored = true;
                    shouldBuy = true; 
                }
            }

            if (shouldBuy)
            {
                try
                {
                    _orderService.Buy(code, 1, price);
                    Placed?.Invoke(new PlacedEventArgs(code, price));
                }
                catch (Exception ex)
                {
                    Errored?.Invoke(new ErroredEventArgs(code, price, ex));
                }
            }
            else
            {
                // order has already been placed or errored
            }
        }
        else
        {
            // price is above threshold, do nothing
        }
    }
}
