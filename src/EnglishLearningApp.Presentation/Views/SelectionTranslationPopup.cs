using EnglishLearningApp.Application.Interfaces;
using EnglishLearningApp.Presentation.ViewModels;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Documents;
using Microsoft.UI.Xaml.Input;
using Windows.Foundation;
using Windows.System;

namespace EnglishLearningApp.Presentation.Views;

/// <summary>
/// Shows the translation of the text that the user selects in a read-only TextBlock inside an element, or in the
/// element itself. Text inputs are not affected.
/// </summary>
public sealed class SelectionTranslationPopup
{
    private readonly SelectionTranslationViewModel _viewModel;
    private readonly Microsoft.UI.Dispatching.DispatcherQueueTimer _timer;
    private TextBlock? _pressed; // The text of the current pointer gesture.
    private TextBlock? _pending;
    private double? _pointerX; // Relative to the pending text. Null after a selection with the keyboard.
    private (TextBlock Text, int Start, int End, string Selected)? _translated;

    // The state of the open popup.
    private readonly PointerEventHandler _closeOnPointer;
    private readonly KeyEventHandler _closeOnEscape;
    private Popup? _popup; // Without light dismiss, so that a press or a scroll outside closes it.
    private UIElement? _root;
    private TextBlock? _target;
    private long _textChangedToken;
    private Point _selectionTop;
    private Point _selectionBottom;

    private SelectionTranslationPopup(FrameworkElement element, SelectionTranslationViewModel viewModel)
    {
        _viewModel = viewModel;
        _closeOnPointer = (_, _) => Close(); // It does not handle the event, so a click or a drag works at once.
        _closeOnEscape = OnPopupKeyDown;

        // One request for a double click or a held arrow key.
        _timer = element.DispatcherQueue.CreateTimer();
        _timer.Interval = TimeSpan.FromMilliseconds(300);
        _timer.IsRepeating = false;
        _timer.Tick += (_, _) => TranslateSelection();

        // TextBlock marks these events as handled.
        element.AddHandler(UIElement.PointerPressedEvent, new PointerEventHandler(OnPointerPressed), true);
        element.AddHandler(UIElement.PointerReleasedEvent, new PointerEventHandler(OnPointerEnded), true);
        element.AddHandler(UIElement.PointerCaptureLostEvent, new PointerEventHandler(OnPointerEnded), true);
        element.AddHandler(UIElement.KeyDownEvent, new KeyEventHandler(OnKeyDown), true);
        element.AddHandler(UIElement.KeyUpEvent, new KeyEventHandler(OnKeyUp), true);
        element.Unloaded += (_, _) =>
        {
            _timer.Stop();
            _pressed = null;
            _pending = null;
            _translated = null;
            Close();
        };
    }

    // The element holds the popup through its event handlers, so both have the same lifetime.
    public static void Attach(FrameworkElement element, SelectionTranslationViewModel viewModel) =>
        _ = new SelectionTranslationPopup(element, viewModel);

    private void OnPointerPressed(object sender, PointerRoutedEventArgs e)
    {
        _timer.Stop();
        _pressed = null;

        // A press on a text starts a new selection, so the same text can be translated again. A right click opens
        // the copy menu and keeps the selection.
        if (e.OriginalSource is TextBlock { IsTextSelectionEnabled: true } text
            && e.GetCurrentPoint(text).Properties is { IsRightButtonPressed: false, IsMiddleButtonPressed: false })
        {
            _pressed = text;
            _translated = null;
        }
    }

    // A gesture ends with a release, a lost capture or both. The source of these events can be another element,
    // for example after a drag that ends outside of the text.
    private void OnPointerEnded(object sender, PointerRoutedEventArgs e)
    {
        if (_pressed is { } text)
        {
            _pressed = null;
            Schedule(text, e.GetCurrentPoint(text).Position.X);
        }
    }

    private void OnKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == VirtualKey.Escape
            || (IsSelectionKey(e.Key) && e.OriginalSource is TextBlock { IsTextSelectionEnabled: true }))
        {
            _timer.Stop();
        }
    }

    private void OnKeyUp(object sender, KeyRoutedEventArgs e)
    {
        if (IsSelectionKey(e.Key) && e.OriginalSource is TextBlock { IsTextSelectionEnabled: true } text)
        {
            Schedule(text, null);
        }
    }

    // Other keys, such as Ctrl+C, must not move the popup or stop a pending translation.
    private static bool IsSelectionKey(VirtualKey key) => key is VirtualKey.A or VirtualKey.Left
        or VirtualKey.Right or VirtualKey.Up or VirtualKey.Down or VirtualKey.Home or VirtualKey.End
        or VirtualKey.PageUp or VirtualKey.PageDown;

    private void Schedule(TextBlock text, double? pointerX)
    {
        _pending = text;
        _pointerX = pointerX;
        _timer.Stop();
        _timer.Start();
    }

    private void TranslateSelection()
    {
        if (_pending is not { IsLoaded: true, XamlRoot: not null } text)
        {
            return;
        }

        var selected = GetSelectedText(text).Trim();
        if (!ITextTranslator.IsTranslatable(selected))
        {
            // The open popup belongs to a selection that no longer exists.
            _translated = null;
            Close();
            return;
        }

        // Another key or click must not show the same selection again.
        var selection = (text, text.SelectionStart.Offset, text.SelectionEnd.Offset, selected);
        if (selection == _translated)
        {
            return;
        }

        _translated = selection;
        Show(text);
        _ = _viewModel.TranslateAsync(selected); // It handles its errors.
    }

    private static string GetSelectedText(TextBlock text)
    {
        if (text.SelectedText.Length > 0 || text.SelectionStart is not { } start || text.SelectionEnd is not { } end)
        {
            return text.SelectedText;
        }

        // SelectedText can be empty for a text that consists of several runs.
        return string.Concat(text.Inlines.OfType<Run>().Select(run =>
        {
            var offset = run.ContentStart.Offset;
            var from = Math.Clamp(start.Offset - offset, 0, run.Text.Length);
            var to = Math.Clamp(end.Offset - offset, 0, run.Text.Length);
            return to > from ? run.Text[from..to] : string.Empty;
        }));
    }

    private void Show(TextBlock text)
    {
        // A selection that grows with the keyboard keeps the open popup.
        if (_popup is not null && _target == text)
        {
            return;
        }

        Close();
        var xamlRoot = text.XamlRoot;
        var root = xamlRoot.Content;

        // The popup goes below the selection or above it, never over it.
        var first = text.SelectionStart.GetCharacterRect(LogicalDirection.Forward);
        var last = text.SelectionEnd.GetCharacterRect(LogicalDirection.Backward);
        var x = _pointerX is { } pointerX ? Math.Clamp(pointerX, 0, text.ActualWidth) : last.X;
        var toRoot = text.TransformToVisual(root);
        _selectionTop = toRoot.TransformPoint(new Point(x, Math.Min(first.Y, last.Y)));
        _selectionBottom = toRoot.TransformPoint(
            new Point(x, Math.Max(first.Y + first.Height, last.Y + last.Height)));

        // The theme is set on the root element of the window, and a popup is outside of it.
        var view = new SelectionTranslationView(_viewModel) { RequestedTheme = text.ActualTheme };
        _popup = new Popup
        {
            Child = view,
            XamlRoot = xamlRoot,
            IsLightDismissEnabled = false,
            ShouldConstrainToRootBounds = true
        };
        _root = root;
        _target = text;

        // Events inside the popup do not reach the root, so these handlers see only input outside of it.
        root.AddHandler(UIElement.PointerPressedEvent, _closeOnPointer, true);
        root.AddHandler(UIElement.PointerWheelChangedEvent, _closeOnPointer, true);
        root.AddHandler(UIElement.KeyDownEvent, _closeOnEscape, true);
        view.AddHandler(UIElement.KeyDownEvent, _closeOnEscape, true);
        view.SizeChanged += OnViewSizeChanged;
        xamlRoot.Changed += OnXamlRootChanged;
        text.Unloaded += OnTargetUnloaded;
        _textChangedToken = text.RegisterPropertyChangedCallback(TextBlock.TextProperty, OnTargetTextChanged);

        Place();
        _popup.IsOpen = true;
    }

    // Keeps the popup inside the window. Its size changes when the translation arrives.
    private void Place()
    {
        if (_popup is not { Child: FrameworkElement view } popup)
        {
            return;
        }

        const double margin = 8;
        var window = popup.XamlRoot.Size;
        popup.HorizontalOffset = Math.Clamp(
            _selectionBottom.X, margin, Math.Max(margin, window.Width - view.ActualWidth - margin));
        var below = _selectionBottom.Y + margin;
        popup.VerticalOffset = below + view.ActualHeight <= window.Height - margin
            ? below
            : Math.Max(margin, _selectionTop.Y - margin - view.ActualHeight);
    }

    private void OnViewSizeChanged(object sender, SizeChangedEventArgs e) => Place();

    private void OnPopupKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == VirtualKey.Escape)
        {
            Close();
            e.Handled = true;
        }
    }

    // The window was resized, so the position is no longer right.
    private void OnXamlRootChanged(XamlRoot sender, XamlRootChangedEventArgs args) => Close();

    private void OnTargetUnloaded(object sender, RoutedEventArgs e) => Close();

    // A template can show the next exercise in the same TextBlock.
    private void OnTargetTextChanged(DependencyObject sender, DependencyProperty property)
    {
        _translated = null;
        Close();
    }

    private void Close()
    {
        if (_popup is not { Child: SelectionTranslationView view } popup)
        {
            return;
        }

        _popup = null;
        if (_root is not null)
        {
            _root.RemoveHandler(UIElement.PointerPressedEvent, _closeOnPointer);
            _root.RemoveHandler(UIElement.PointerWheelChangedEvent, _closeOnPointer);
            _root.RemoveHandler(UIElement.KeyDownEvent, _closeOnEscape);
        }

        view.RemoveHandler(UIElement.KeyDownEvent, _closeOnEscape);
        view.SizeChanged -= OnViewSizeChanged;
        popup.XamlRoot.Changed -= OnXamlRootChanged;
        if (_target is not null)
        {
            _target.Unloaded -= OnTargetUnloaded;
            _target.UnregisterPropertyChangedCallback(TextBlock.TextProperty, _textChangedToken);
        }

        _root = null;
        _target = null;
        _viewModel.Cancel(); // The model becomes free for the exercises.
        popup.IsOpen = false;
        view.Detach();
    }
}
