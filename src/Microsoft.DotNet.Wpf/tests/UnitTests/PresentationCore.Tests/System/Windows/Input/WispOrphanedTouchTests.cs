// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Reflection;
using System.Windows.Input.StylusWisp;

namespace System.Windows.Input;

public sealed class WispOrphanedTouchTests
{
    [WpfTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void OrphanedContact_InvalidatesPendingOrDetachedReplay(bool detached)
    {
        using MouseStateScope state = new();
        using TestStylusDevice contact = new(-1);
        state.Activate(contact);
        WispLogic.StagingAreaInputItemList queue = contact.TouchDevice.StoredStagingAreaItems;
        queue.AddItem(new StagingAreaInputItem(false));
        if (detached)
        {
            queue.Clear();
        }
        long version = queue.Version;

        contact.TouchDevice.OnOrphaned();

        Assert.Empty(queue);
        Assert.NotEqual(version, queue.Version);
        Assert.False(contact.TouchDevice.PromotingToOther);
        Assert.Null(state.Logic.CurrentMousePromotionStylusDevice);
    }

    [WpfTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void OrphanedContact_CancellationAtDeactivation_DoesNotRestorePromotion(bool reenable)
    {
        using MouseStateScope state = new();
        using TestStylusDevice contact = new(-1);
        state.Activate(contact);
        contact.TouchDevice.OnOrphaned();
        if (reenable)
        {
            state.Reenable(contact);
        }
        bool cancelled = false;
        bool promotingAfterCancellation = true;
        EventHandler cancel = (_, _) =>
        {
            ((IManipulator)contact.TouchDevice).ManipulationEnded(cancel: true);
            cancelled = true;
            promotingAfterCancellation = contact.TouchDevice.PromotingToOther;
        };
        contact.TouchDevice.Deactivated += cancel;
        try
        {
            contact.TouchDevice.OnDeactivate();

            Assert.True(cancelled);
            Assert.False(promotingAfterCancellation);
            Assert.Empty(contact.TouchDevice.StoredStagingAreaItems);
            Assert.Equal(MouseButtonState.Released, state.Logic.GetMouseLeftOrRightButtonState(true));
        }
        finally
        {
            contact.TouchDevice.Deactivated -= cancel;
        }
    }

    [WpfTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void OrphanedContact_NullPromotionOwner_DoesNotReplayStoredInput(bool reenable)
    {
        using MouseStateScope state = new();
        using TestStylusDevice contact = new(-1);
        state.Activate(contact);
        contact.TouchDevice.OnOrphaned();
        if (reenable)
        {
            state.Reenable(contact);
        }
        Assert.Null(state.Logic.CurrentMousePromotionStylusDevice);
        StylusEventArgs input = new(contact.StylusDevice, 0)
        {
            RoutedEvent = Stylus.StylusDownEvent
        };
        StagingAreaInputItem item = new(false);
        item.Reset(input, null);
        contact.TouchDevice.StoredStagingAreaItems.AddItem(item);

        state.Logic.PromoteStoredItemsToMouse(contact.TouchDevice);

        Assert.Equal(RawMouseActions.AbsoluteMove,
            contact.GetMouseActionsFromStylusEventAndPlaybackCachedDown(Stylus.StylusMoveEvent, input));
        Assert.False(contact.SentMouseDown);
        Assert.Equal(MouseButtonState.Released, state.Logic.GetMouseLeftOrRightButtonState(true));
    }

    [WpfTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void OrphanedContact_UpAfterReenable_ResetsDeviceState(bool newerContactActive)
    {
        using MouseStateScope state = new();
        using TestStylusDevice contact = new(-1);
        using TestStylusDevice newer = new(-2);
        state.Activate(contact);
        state.Press(contact, left: true);
        // State a tap leaves behind until its up is promoted.
        MouseStateScope.Set(contact, "_fBlockMouseMoveChanges", true);
        MouseStateScope.Set(contact, "_seenDoubleTapGesture", true);
        MouseStateScope.Set(contact, "_sawMouseButton1Down", true);
        contact.TouchDevice.OnOrphaned();
        if (newerContactActive)
        {
            state.Activate(newer);
        }
        state.Reenable(contact);
        StylusEventArgs up = new(contact.StylusDevice, 0) { RoutedEvent = Stylus.StylusUpEvent };
        StagingAreaInputItem item = new(false);
        item.Reset(up, null);

        typeof(WispLogic).GetMethod("PromoteMainUpToTouch", BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(state.Logic, [contact, item, true]);

        Assert.False(contact.TouchDevice.IsActive);
        Assert.False(MouseStateScope.Get<bool>(contact, "_seenDoubleTapGesture"));
        Assert.False(MouseStateScope.Get<bool>(contact, "_sawMouseButton1Down"));
        Assert.Equal(RawMouseActions.AbsoluteMove,
            contact.GetMouseActionsFromStylusEventAndPlaybackCachedDown(Stylus.StylusMoveEvent, up));
        Assert.Equal(MouseButtonState.Released, state.Logic.GetMouseLeftOrRightButtonState(true));
    }

    [WpfFact]
    public void OrphanedContact_ManipulationCancelledAtUpAfterReenable_DoesNotReplayStoredInput()
    {
        using MouseStateScope state = new();
        using TestStylusDevice contact = new(-1);
        WispStylusTouchDevice touch = contact.TouchDevice;
        touch.BeginContact();
        state.Activate(contact);
        state.Press(contact, left: true);
        touch.OnOrphaned();
        state.Reenable(contact);
        // The contact keeps queueing behind its manipulation after the owner is re-enabled.
        typeof(TouchDevice).GetProperty("PromotingToManipulation", BindingFlags.Instance | BindingFlags.NonPublic)!
            .SetValue(touch, true);
        touch.StoredStagingAreaItems.AddItem(Item(contact, Stylus.StylusDownEvent));
        // Replaying the stored down would block move promotion again.
        MouseStateScope.Set(contact, "_fBlockMouseMoveChanges", false);
        object revision = state.Revision(left: true);
        EventHandler cancel = (_, _) => ((IManipulator)touch).ManipulationEnded(cancel: true);
        touch.Deactivated += cancel;
        try
        {
            typeof(WispLogic).GetMethod("PromoteMainUpToTouch", BindingFlags.Instance | BindingFlags.NonPublic)!
                .Invoke(state.Logic, [contact, Item(contact, Stylus.StylusUpEvent), true]);

            Assert.False(touch.IsActive);
            Assert.False(MouseStateScope.Get<bool>(contact, "_fBlockMouseMoveChanges"));
            Assert.Equal(revision, state.Revision(left: true));
            Assert.Equal(MouseButtonState.Released, state.Logic.GetMouseLeftOrRightButtonState(true));
        }
        finally
        {
            touch.Deactivated -= cancel;
        }
    }

    [WpfTheory]
    [InlineData(true, false)]
    [InlineData(false, false)]
    [InlineData(true, true)]
    [InlineData(false, true)]
    public void AbandonedPress_DoesNotReleaseButtonPressedByOthers(bool left, bool orphan)
    {
        using MouseStateScope state = new();
        using TestStylusDevice contact = new(-1);
        state.Activate(contact);
        // The button is already pressed, e.g. by the physical mouse.
        Assert.True(state.Logic.UpdateMouseButtonState(Press(left), null));
        MouseStateScope.Set(contact, "_fInAir", false);
        MouseStateScope.Set(contact, "_fLeftButtonDownTrigger", left);
        Assert.False(contact.PromoteMouseButtonPress(Press(left)));

        if (orphan)
        {
            contact.TouchDevice.OnOrphaned();
        }
        else
        {
            contact.AbandonPromotedMouseButton();
        }

        Assert.Equal(MouseButtonState.Pressed, state.Logic.GetMouseLeftOrRightButtonState(left));
        Assert.Equal(RawMouseActions.None, state.Up(contact));
    }

    [WpfFact]
    public void OrphanedContact_IsNoLongerPrimary()
    {
        using MouseStateScope state = new();
        using TestStylusDevice orphan = new(-1);
        using TestStylusDevice newer = new(-2);
        state.Activate(orphan);
        Assert.True(orphan.TouchDevice.IsPrimary);

        orphan.TouchDevice.OnOrphaned();
        state.Activate(newer);

        Assert.False(orphan.TouchDevice.IsPrimary);
        Assert.True(newer.TouchDevice.IsPrimary);
    }

    [WpfTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void OrphanedContact_ReenableBeforeUp_DoesNotRestoreAbandonedPress(bool left)
    {
        using MouseStateScope state = new();
        using TestStylusDevice contact = new(-1);
        state.Activate(contact);
        state.Press(contact, left);
        Assert.False(contact.InAir);
        Assert.True(contact.GestureWasFired);

        contact.TouchDevice.OnOrphaned();

        Assert.True(contact.TouchDevice.IsOrphaned);
        Assert.False(contact.SentMouseDown);
        Assert.Equal(MouseButtonState.Released, state.Logic.GetMouseLeftOrRightButtonState(left));
        state.Reenable(contact);
        Assert.False(contact.SentMouseDown);
        Assert.Equal(MouseButtonState.Released, state.Logic.GetMouseLeftOrRightButtonState(left));

        Assert.Equal(RawMouseActions.None, state.Up(contact));
        contact.TouchDevice.OnDeactivate();
        state.Activate(contact);
        state.Press(contact, left);
        Assert.False(contact.TouchDevice.IsOrphaned);
        state.Reenable(contact);
        Assert.Equal(MouseButtonState.Pressed, state.Logic.GetMouseLeftOrRightButtonState(left));
        Assert.Equal(Release(left), state.Up(contact));
    }

    [WpfTheory]
    [InlineData(true, true, false)]
    [InlineData(true, false, false)]
    [InlineData(false, true, false)]
    [InlineData(false, false, false)]
    [InlineData(true, true, true)]
    [InlineData(true, false, true)]
    [InlineData(false, true, true)]
    [InlineData(false, false, true)]
    public void OrphanedContact_ReenableAndLateUp_PreserveNewContactPress(
        bool oldLeft, bool newLeft, bool disabledUp)
    {
        using MouseStateScope state = new();
        using TestStylusDevice oldContact = new(-1);
        using TestStylusDevice newContact = new(-2);
        state.Activate(oldContact);
        state.Press(oldContact, oldLeft);
        oldContact.TouchDevice.OnOrphaned();
        state.Activate(newContact);
        state.Press(newContact, newLeft);
        Assert.Same(newContact, state.Logic.CurrentMousePromotionStylusDevice);

        // The old contact can become current again when its queued input is processed.
        state.Reenable(oldContact);

        Assert.Equal(MouseButtonState.Pressed, state.Logic.GetMouseLeftOrRightButtonState(newLeft));
        Assert.Equal(newLeft == oldLeft ? MouseButtonState.Pressed : MouseButtonState.Released,
            state.Logic.GetMouseLeftOrRightButtonState(oldLeft));
        if (disabledUp)
        {
            oldContact.AbandonPromotedMouseButton();
            oldContact.ResetStateForStylusUp();
        }
        else
        {
            Assert.Equal(RawMouseActions.None, state.Up(oldContact));
        }
        oldContact.TouchDevice.OnDeactivate();

        Assert.Same(newContact, state.Logic.CurrentMousePromotionStylusDevice);
        Assert.Equal(MouseButtonState.Pressed, state.Logic.GetMouseLeftOrRightButtonState(newLeft));
        Assert.Equal(Release(newLeft), state.Up(newContact));
        Assert.Equal(MouseButtonState.Released, state.Logic.GetMouseLeftOrRightButtonState(newLeft));
    }

    [WpfTheory]
    [InlineData(true, false)]
    [InlineData(false, false)]
    [InlineData(true, true)]
    [InlineData(false, true)]
    public void NonOrphanedStylus_Reenable_PreservesExistingStateRules(bool left, bool inAir)
    {
        using MouseStateScope state = new();
        using TestStylusDevice stylus = new(-1);
        state.Press(stylus, left);
        MouseStateScope.Set(stylus, "_fInAir", inAir);

        state.Reenable(stylus);

        Assert.Equal(inAir ? MouseButtonState.Released : MouseButtonState.Pressed,
            state.Logic.GetMouseLeftOrRightButtonState(left));
        Assert.Equal(MouseButtonState.Released, state.Logic.GetMouseLeftOrRightButtonState(!left));
    }

    [WpfTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void NonOrphanedStylus_ReenableWithoutGesture_ReleasesState(bool left)
    {
        using MouseStateScope state = new();
        using TestStylusDevice stylus = new(-1);
        state.Press(stylus, left);
        MouseStateScope.Set(stylus, "_fGestureWasFired", false);

        state.Reenable(stylus);

        Assert.Equal(MouseButtonState.Released, state.Logic.GetMouseLeftOrRightButtonState(true));
        Assert.Equal(MouseButtonState.Released, state.Logic.GetMouseLeftOrRightButtonState(false));
    }

    private static RawMouseActions Press(bool left) =>
        left ? RawMouseActions.Button1Press : RawMouseActions.Button2Press;

    private static RawMouseActions Release(bool left) =>
        left ? RawMouseActions.Button1Release : RawMouseActions.Button2Release;

    private static StagingAreaInputItem Item(TestStylusDevice stylus, RoutedEvent routedEvent)
    {
        StagingAreaInputItem item = new(false);
        item.Reset(new StylusEventArgs(stylus.StylusDevice, 0) { RoutedEvent = routedEvent }, null);
        return item;
    }

    // These contacts exercise bookkeeping only and have no tablet capable of native input.
    private sealed class TestStylusDevice(int id) : WispStylusDevice(null, "Orphaned contact", id, false, null)
    {
        private bool _lifetimeEnded;
        internal override TabletDevice TabletDevice => null!;
        internal override bool IsValid => !_lifetimeEnded;

        protected override void Dispose(bool disposing)
        {
            if (TouchDevice.IsActive)
            {
                TouchDevice.OnDeactivate();
            }
            base.Dispose(disposing);
            _lifetimeEnded = true;
        }
    }

    private sealed class MouseStateScope : IDisposable
    {
        private const BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;
        private static readonly FieldInfo s_currentStylus =
            typeof(WispLogic).GetField("_currentStylusDevice", PrivateInstance)!;
        private readonly object? _previousStylus;
        private readonly object? _previousPromotionOwner;
        private readonly MouseButtonState _leftBefore;
        private readonly MouseButtonState _rightBefore;

        internal MouseStateScope()
        {
            Logic = StylusLogic.GetCurrentStylusLogicAs<WispLogic>();
            _previousStylus = s_currentStylus.GetValue(Logic);
            _previousPromotionOwner = Logic.CurrentMousePromotionStylusDevice;
            _leftBefore = Logic.GetMouseLeftOrRightButtonState(true);
            _rightBefore = Logic.GetMouseLeftOrRightButtonState(false);
            Logic.UpdateMouseButtonState(RawMouseActions.Button1Release, null);
            Logic.UpdateMouseButtonState(RawMouseActions.Button2Release, null);
        }

        internal WispLogic Logic { get; }

        internal static void Set(TestStylusDevice stylus, string field, object value) =>
            typeof(WispStylusDevice).GetField(field, PrivateInstance)!.SetValue(stylus, value);

        internal static T Get<T>(TestStylusDevice stylus, string field) =>
            (T)typeof(WispStylusDevice).GetField(field, PrivateInstance)!.GetValue(stylus)!;

        internal void Activate(TestStylusDevice stylus) => stylus.TouchDevice.OnActivate();

        internal object Revision(bool left) =>
            typeof(WispLogic).GetField(left ? "_mouseLeftButtonRevision" : "_mouseRightButtonRevision", PrivateInstance)!
                .GetValue(Logic)!;

        internal void Press(TestStylusDevice stylus, bool left)
        {
            Set(stylus, "_fInAir", false);
            Set(stylus, "_fGestureWasFired", true);
            Set(stylus, "_fLeftButtonDownTrigger", left);
            Assert.True(stylus.PromoteMouseButtonPress(WispOrphanedTouchTests.Press(left)));
        }

        internal void Reenable(TestStylusDevice stylus)
        {
            s_currentStylus.SetValue(Logic, stylus);
            // A nonzero, unregistered HWND isolates re-enable from native tablet enumeration.
            Logic.OnWindowEnableChanged(new IntPtr(-1), disabled: false);
        }

        internal RawMouseActions Up(TestStylusDevice stylus) =>
            stylus.GetMouseActionsFromStylusEventAndPlaybackCachedDown(
                Stylus.StylusUpEvent, new StylusEventArgs(stylus.StylusDevice, 0));

        public void Dispose()
        {
            s_currentStylus.SetValue(Logic, _previousStylus);
            Logic.CurrentMousePromotionStylusDevice = _previousPromotionOwner;
            Logic.UpdateMouseButtonState(_leftBefore == MouseButtonState.Pressed
                ? RawMouseActions.Button1Press : RawMouseActions.Button1Release, null);
            Logic.UpdateMouseButtonState(_rightBefore == MouseButtonState.Pressed
                ? RawMouseActions.Button2Press : RawMouseActions.Button2Release, null);
        }
    }
}
