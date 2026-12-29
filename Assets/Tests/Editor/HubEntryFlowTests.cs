using System;
using NUnit.Framework;

/// <summary>The camera flight decorator around IGameFlow: plays the flight once per entry, then hands over.</summary>
public class HubEntryFlowTests
{
    [Test]
    public void WithoutFlight_EnterHubGoesStraightToInnerFlow()
    {
        var inner = new FakeFlow();
        var flow = new HubEntryFlow(inner, null);

        flow.EnterHub();

        Assert.AreEqual(1, inner.HubCalls);
    }

    [Test]
    public void PlaysFlightFirst_AndOnlyEntersHubWhenFlightFinishes_IgnoringDoublePresses()
    {
        var inner = new FakeFlow();
        var flight = new FakeFlight();
        var flow = new HubEntryFlow(inner, flight);

        flow.EnterHub();
        flow.EnterHub();

        Assert.AreEqual(1, flight.PlayCalls, "a second press while flying is ignored");
        Assert.AreEqual(0, inner.HubCalls, "hub is not entered until the flight arrives");

        flight.Finish();
        Assert.AreEqual(1, inner.HubCalls);

        flow.EnterHub();
        Assert.AreEqual(2, flight.PlayCalls, "after arriving, a later entry can fly again");
        flight.Finish();
        Assert.AreEqual(2, inner.HubCalls);
    }

    [Test]
    public void MainMenuAndQuit_PassStraightThrough_WithoutFlight()
    {
        var inner = new FakeFlow();
        var flight = new FakeFlight();
        var flow = new HubEntryFlow(inner, flight);

        flow.EnterMainMenu();
        flow.Quit();

        Assert.AreEqual(1, inner.MainMenuCalls);
        Assert.AreEqual(1, inner.QuitCalls);
        Assert.AreEqual(0, flight.PlayCalls);
    }

    private sealed class FakeFlight : ICameraFlight
    {
        private Action _onFinished;

        public int PlayCalls { get; private set; }

        public void Play(Action onFinished)
        {
            PlayCalls++;
            _onFinished = onFinished;
        }

        public void Finish()
        {
            Action done = _onFinished;
            _onFinished = null;
            done?.Invoke();
        }
    }

    private sealed class FakeFlow : IGameFlow
    {
        public int HubCalls { get; private set; }
        public int MainMenuCalls { get; private set; }
        public int QuitCalls { get; private set; }

        public void EnterHub() => HubCalls++;
        public void EnterMainMenu() => MainMenuCalls++;
        public void Quit() => QuitCalls++;
    }
}
