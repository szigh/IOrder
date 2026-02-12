using IOrderImplementation;
using Moq;

namespace IOrderImplementationTests;

public class OrderTests
{
    private Mock<IOrderService> _mockOrderService;
    private const decimal _threshold = 100m;

    [SetUp]
    public void Setup()
    {
        _mockOrderService = new Mock<IOrderService>();
    }

    [Test]
    public void WhenPriceBelowThreshold_ShouldBuy()
    {
        var order = new Order(_mockOrderService.Object, _threshold);
        var code = "ICAP";
        var price = 99m;

        order.RespondToTick(code, price);

        _mockOrderService.Verify(x => x.Buy(code, 1, price), Times.Once);
    }

    [Test]
    public void WhenPriceAboveThreshold_ShouldNotBuy()
    {
        var order = new Order(_mockOrderService.Object, _threshold);
        var code = "ICAP";
        var price = 101m;

        order.RespondToTick(code, price);

        _mockOrderService.Verify(x => 
            x.Buy(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<decimal>()), Times.Never);
    }

    [Test]
    public void WhenPriceEqualsThreshold_ShouldNotCallBuy()
    {
        var order = new Order(_mockOrderService.Object, _threshold);
        var code = "ICAP";
        var price = _threshold;

        order.RespondToTick(code, price);

        _mockOrderService.Verify(x => 
            x.Buy(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<decimal>()), Times.Never);
    }

    [Test]
    public void PlacedEventRaised()
    {
        var order = new Order(_mockOrderService.Object, _threshold);
        var code = "ICAP";
        var price = 99m;

        PlacedEventArgs placedEventArgs = null;
        order.Placed += e => placedEventArgs = e;
        ErroredEventArgs erroredEventArgs = null;
        order.Errored += e => erroredEventArgs = e;

        order.RespondToTick(code, price);

        Assert.That(placedEventArgs, Is.Not.Null);
        Assert.That(placedEventArgs.Code, Is.EqualTo(code));
        Assert.That(placedEventArgs.Price, Is.EqualTo(price));
        Assert.That(erroredEventArgs, Is.Null);
    }

    [Test]
    public void WhenBuyThrowsException_ShouldRaiseErrored()
    {
        var expectedException = new Exception("Buy failed");
        _mockOrderService.Setup(x => x.Buy(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<decimal>()))
            .Throws(expectedException);

        var order = new Order(_mockOrderService.Object, _threshold);
        var code = "ICAP";
        var price = 99m;

        PlacedEventArgs placedEventArgs = null;
        order.Placed += e => placedEventArgs = e;
        ErroredEventArgs erroredEventArgs = null;
        order.Errored += e => erroredEventArgs = e;

        order.RespondToTick(code, price);

        Assert.That(erroredEventArgs, Is.Not.Null);
        Assert.That(erroredEventArgs.Code, Is.EqualTo(code));
        Assert.That(erroredEventArgs.Price, Is.EqualTo(price));
        Assert.That(erroredEventArgs.GetException(), Is.EqualTo(expectedException));
        Assert.That(placedEventArgs, Is.Null);
    }

    [Test]
    public void MultipleBuySignals_ShouldBuyOnce()
    {
        var order = new Order(_mockOrderService.Object, _threshold);
        var code = "ICAP";
        var price = 99m;

        order.RespondToTick(code, price);
        order.RespondToTick(code, price);
        order.RespondToTick(code, price);

        _mockOrderService.Verify(x => 
            x.Buy(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<decimal>()), Times.Once);
    }

    [Test]
    public void AfterError_ShouldNotAttemptBuy()
    {
        _mockOrderService.Setup(x => x.Buy(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<decimal>()))
            .Throws(new Exception("Buy failed"));

        var order = new Order(_mockOrderService.Object, _threshold);

        var placedCalled = 0;
        var erroredCalled = 0;
        order.Placed += _ => placedCalled++;
        ErroredEventArgs erroredEventArgs = null;
        order.Errored += e =>
        {
            erroredCalled++;
            erroredEventArgs = e;
        };

        //two buy signals: first will error, preventing second from attempting buy
        order.RespondToTick("CODE1", 95m);
        order.RespondToTick("CODE2", 90m);

        _mockOrderService.Verify(x => 
            x.Buy(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<decimal>()), Times.Once);

        Assert.That(placedCalled, Is.EqualTo(0));
        Assert.That(erroredCalled, Is.EqualTo(1));
        Assert.That(erroredEventArgs, Is.Not.Null);
        Assert.That(erroredEventArgs.Code, Is.EqualTo("CODE1"));
    }

    [Test]
    public void MultipleThreads_ShouldOnlyBuyOnce()
    {
        var order = new Order(_mockOrderService.Object, _threshold);
        var code = "ICAP";
        var price = 99m;

        var threadCount = 10;
        var tasks = new Task[threadCount];
        var barrier = new Barrier(threadCount + 1); // +1 for main thread

        for (int i = 0; i < threadCount; i++)
        {
            tasks[i] = Task.Run(() =>
            {
                barrier.SignalAndWait();
                order.RespondToTick(code, price);
            });
        }

        barrier.SignalAndWait(); // Release all threads
        Task.WaitAll(tasks);

        _mockOrderService.Verify(x => x.Buy(code, 1, price), Times.Once);
    }
}
