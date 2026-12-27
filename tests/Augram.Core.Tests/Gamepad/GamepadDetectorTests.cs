using Augram.Core.Gamepad;
using Augram.Core.Mapping;
using Xunit;

namespace Augram.Core.Tests.Gamepad;

/// <summary>What a pad's reports fire (plan 0016 decisions 2, 3 and 7): presses with their held set, swipes and what is not one, and Record.</summary>
public sealed class GamepadDetectorTests
{
    private static readonly Trigger DownSwipe = Trigger.ForGamepad(new GamepadInput.Swipe(SwipeDirection.Down));

    private readonly GamepadDetector _detector = new();

    [Theory]
    [InlineData(0, -500, SwipeDirection.Up)]
    [InlineData(60, 500, SwipeDirection.Down)]
    [InlineData(-900, 100, SwipeDirection.Left)]
    [InlineData(700, -200, SwipeDirection.Right)]
    public void ASwipe_FiresWhenTheFingerLifts(int x, int y, SwipeDirection direction)
    {
        Assert.Empty(Feed(Idle, Finger(1000, 540), Finger(1000 + (x / 2), 540 + (y / 2)), Finger(1000 + x, 540 + y)));

        Assert.Equal(Trigger.ForGamepad(new GamepadInput.Swipe(direction)), Assert.Single(_detector.Next(Idle, 200)));
    }

    [Fact]
    public void TwoFingersTheSameWay_AreATwoFingerSwipe_EvenWhenOneLiftsFirst()
    {
        var fired = Feed(Idle, Finger(600, 200), Two(600, 260, 900, 200), Two(600, 700, 900, 720), new(0, default, At(2, 900, 740)), Idle);

        Assert.Equal(Trigger.ForGamepad(new GamepadInput.Swipe(SwipeDirection.Down, 2)), Assert.Single(fired));
    }

    [Fact]
    public void ASwipeHoldsTheButtonsDownWhenTheFingerLanded()
    {
        var fired = Feed(Idle, new(GamepadButtons.Create), Finger(900, 100, GamepadButtons.Create), Finger(900, 700, GamepadButtons.Create), new(GamepadButtons.Create));

        Assert.Equal("Create + swipe down", fired[^1].KindPhrase);
    }

    [Fact]
    public void ATap_ADiagonal_AndTwoFingersApart_AreNoSwipe()
    {
        Assert.Empty(Feed(Idle, Finger(900, 500), Finger(930, 600), Idle));
        Assert.Empty(Feed(Finger(300, 100), Finger(900, 700), Idle));
        Assert.Empty(Feed(Two(600, 500, 900, 500), Two(200, 500, 1400, 500), Idle));
    }

    [Fact]
    public void ASlowTouch_IsNoSwipe()
    {
        Feed(Idle, Finger(900, 100));

        Assert.Empty(_detector.Next(Finger(900, 700), GamepadDetector.MaxSwipeMs));
        Assert.Empty(_detector.Next(Idle, GamepadDetector.MaxSwipeMs + 100));
    }

    [Fact]
    public void AButtonPressedDuringTheTouch_MakesItNoSwipe_ButStillFires()
    {
        var fired = Feed(Idle, Finger(900, 100), Finger(900, 300, GamepadButtons.TouchpadClick), Finger(900, 700), Idle);

        Assert.Equal(new GamepadInput.Press(GamepadButtons.TouchpadClick), Assert.Single(fired).Input);
    }

    [Fact]
    public void APress_FiresOnce_WithTheOthersHeld()
    {
        var both = GamepadButtons.Create | GamepadButtons.DpadLeft;
        var fired = Feed(Idle, new(GamepadButtons.Create), new(both), new(both, At(1, 5, 5)), new(GamepadButtons.Create), Idle);

        Assert.Equal(["Create", "Create + D-pad left"], fired.Select(trigger => trigger.KindPhrase));
    }

    [Fact]
    public void WhatIsDownAlready_WhenReadingBegins_FiresNothing()
    {
        Assert.Empty(Feed(Finger(900, 100, GamepadButtons.South), Finger(900, 700, GamepadButtons.South), Idle));

        _detector.Reset();
        Assert.Empty(Feed(new GamepadState(GamepadButtons.South)));
        Assert.Equal(DownSwipe, Assert.Single(Feed(Idle, Finger(900, 100), Finger(900, 700), Idle)));
    }

    [Fact]
    public void Record_TakesACombinationAtTheFirstRelease_AndASwipeAtOnce()
    {
        var recorder = new GamepadRecorder();
        Assert.Null(recorder.Next(new(GamepadButtons.R2), 0));
        Assert.Null(recorder.Next(Idle, 10)); // R2 was held before the recording began
        Assert.Null(recorder.Next(new(GamepadButtons.Create), 20));
        Assert.Null(recorder.Next(new(GamepadButtons.Create | GamepadButtons.DpadLeft), 30));
        Assert.Equal("Create + D-pad left", recorder.Next(new(GamepadButtons.DpadLeft), 40)?.KindPhrase);

        recorder = new GamepadRecorder();
        Assert.Null(recorder.Next(Idle, 0));
        Assert.Null(recorder.Next(new(GamepadButtons.Create), 10));
        Assert.Null(recorder.Next(Finger(900, 100, GamepadButtons.Create), 20));
        Assert.Null(recorder.Next(Finger(900, 700, GamepadButtons.Create), 90));
        Assert.Equal("Create + swipe down", recorder.Next(new(GamepadButtons.Create), 100)?.KindPhrase);
    }

    private static GamepadState Idle => new(GamepadButtons.None);

    private static GamepadTouch At(int id, int x, int y) => new(true, id, x, y);

    private static GamepadState Finger(int x, int y, GamepadButtons buttons = GamepadButtons.None) => new(buttons, At(1, x, y));

    private static GamepadState Two(int x1, int y1, int x2, int y2) => new(GamepadButtons.None, At(1, x1, y1), At(2, x2, y2));

    private List<Trigger.GamepadTrigger> Feed(params GamepadState[] states)
        => [.. states.SelectMany((state, index) => _detector.Next(state, index * 20))];
}
