using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.Text;
using System.Windows.Input;

namespace Material.Components.Maui;


[ContentProperty(nameof(SubFabs))]
public partial class GooeyFabGroup : Grid, IItemsSourceElement
{
    private readonly Grid _container;
    private readonly Grid _subFabContainer;
    private readonly ContentView _mainFabContainer;
    private readonly Dictionary<View, object?> _itemDataMap = new();
    private readonly HashSet<View> _wiredViews = new();
    private int _animationVersion;
    public event EventHandler? Opened;
    public event EventHandler? Closed;
    public event EventHandler? Opening;
    public event EventHandler? Closing; 
    public event EventHandler<GooeyItemClickedEventArgs>? ItemClicked;
    public static readonly BindableProperty ArcAngleProperty = BindableProperty.Create(
    nameof(ArcAngle), typeof(double), typeof(GooeyFabGroup), 90.0,
    propertyChanged: (bo, ov, nv) => { var g = (GooeyFabGroup)bo; if (g.IsOpen) g.AnimateSubFabsAsync(true); });

    public static readonly BindableProperty ItemSpacingProperty = BindableProperty.Create(
        nameof(ItemSpacing), typeof(double), typeof(GooeyFabGroup), 16.0,
        propertyChanged: (bo, ov, nv) => { var g = (GooeyFabGroup)bo; if (g.IsOpen) g.AnimateSubFabsAsync(true); });

    public double ArcAngle { get => (double)GetValue(ArcAngleProperty); set => SetValue(ArcAngleProperty, value); }
    public double ItemSpacing { get => (double)GetValue(ItemSpacingProperty); set => SetValue(ItemSpacingProperty, value); }
    public static readonly BindableProperty MainFabProperty = BindableProperty.Create(
        nameof(MainFab), typeof(View), typeof(GooeyFabGroup), null,
        propertyChanged: (bo, ov, nv) => ((GooeyFabGroup)bo).OnMainFabChanged((View)nv));

    public static readonly BindableProperty IsOpenProperty = BindableProperty.Create(
        nameof(IsOpen), typeof(bool), typeof(GooeyFabGroup), false,
        propertyChanged: (bo, ov, nv) => ((GooeyFabGroup)bo).AnimateSubFabsAsync((bool)nv));

    public static readonly BindableProperty DistanceProperty = BindableProperty.Create(
        nameof(Distance), typeof(double), typeof(GooeyFabGroup), 80.0,
        propertyChanged: (bo, ov, nv) =>
        {
            var gooey = (GooeyFabGroup)bo;
            if (gooey.IsOpen) gooey.AnimateSubFabsAsync(true); // Re-animate if distance changes while open
        });

    public static readonly BindableProperty PlacementProperty = BindableProperty.Create(
        nameof(Placement), typeof(GooeyPlacement), typeof(GooeyFabGroup), GooeyPlacement.TopLeft,
        propertyChanged: (bo, ov, nv) =>
        {
            var gooey = (GooeyFabGroup)bo;
            if (gooey.IsOpen) gooey.AnimateSubFabsAsync(true);
        });
    public static readonly BindableProperty RotateMainFabOnOpenProperty = BindableProperty.Create(
        nameof(RotateMainFabOnOpen), typeof(bool), typeof(GooeyFabGroup), true);
    public static readonly BindableProperty ItemsSourceProperty = IItemsSourceElement.ItemsSourceProperty;
    public static readonly BindableProperty AutoCloseOnItemClickProperty = BindableProperty.Create(
        nameof(AutoCloseOnItemClick), typeof(bool), typeof(GooeyFabGroup), true);

    public static readonly BindableProperty DisplayMemberPathProperty = BindableProperty.Create(
        nameof(DisplayMemberPath), typeof(string), typeof(GooeyFabGroup), default(string));

    public static readonly BindableProperty IconMemberPathProperty = BindableProperty.Create(
        nameof(IconMemberPath), typeof(string), typeof(GooeyFabGroup), default(string));

    public static readonly BindableProperty ItemCommandProperty = BindableProperty.Create(
        nameof(ItemCommand), typeof(ICommand), typeof(GooeyFabGroup), null);
    public static readonly BindableProperty ItemTemplateProperty = BindableProperty.Create(
        nameof(ItemTemplate), typeof(DataTemplate), typeof(GooeyFabGroup), null);
    public View MainFab
    {
        get => (View)GetValue(MainFabProperty);
        set => SetValue(MainFabProperty, value);
    }

    public bool IsOpen
    {
        get => (bool)GetValue(IsOpenProperty);
        set => SetValue(IsOpenProperty, value);
    }

    public double Distance
    {
        get => (double)GetValue(DistanceProperty);
        set => SetValue(DistanceProperty, value);
    }

    public GooeyPlacement Placement
    {
        get => (GooeyPlacement)GetValue(PlacementProperty);
        set => SetValue(PlacementProperty, value);
    }

    public bool RotateMainFabOnOpen
    {
        get => (bool)GetValue(RotateMainFabOnOpenProperty);
        set => SetValue(RotateMainFabOnOpenProperty, value);
    }

    public IList ItemsSource
    {
        get => (IList)GetValue(ItemsSourceProperty);
        set => SetValue(ItemsSourceProperty, value);
    }

    public DataTemplate ItemTemplate
    {
        get => (DataTemplate)GetValue(ItemTemplateProperty);
        set => SetValue(ItemTemplateProperty, value);
    }
    public bool AutoCloseOnItemClick
    {
        get => (bool)GetValue(AutoCloseOnItemClickProperty);
        set => SetValue(AutoCloseOnItemClickProperty, value);
    }

    public string DisplayMemberPath
    {
        get => (string)GetValue(DisplayMemberPathProperty);
        set => SetValue(DisplayMemberPathProperty, value);
    }

    public string IconMemberPath
    {
        get => (string)GetValue(IconMemberPathProperty);
        set => SetValue(IconMemberPathProperty, value);
    }

    public ICommand? ItemCommand
    {
        get => (ICommand?)GetValue(ItemCommandProperty);
        set => SetValue(ItemCommandProperty, value);
    }

    public ObservableCollection<View> SubFabs { get; } = new();

    public GooeyFabGroup()
    {
        this.SetDynamicResource(property: StyleProperty, "BottomRightGooeyFabStyle");
        this.InputTransparent = true;
        this.CascadeInputTransparent = false;

        RowDefinitions.Add(new RowDefinition(0));
        RowDefinitions.Add(new RowDefinition(GridLength.Auto));
        RowDefinitions.Add(new RowDefinition(0));

        ColumnDefinitions.Add(new ColumnDefinition(0));
        ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto));
        ColumnDefinitions.Add(new ColumnDefinition(0));

        _mainFabContainer = new ContentView
        {
            HorizontalOptions = LayoutOptions.Center,
            VerticalOptions = LayoutOptions.Center
        };
        Grid.SetRow(_mainFabContainer, 1);
        Grid.SetColumn(_mainFabContainer, 1);
        this.Children.Add(_mainFabContainer);

        SubFabs.CollectionChanged += OnSubFabsChanged;

        var tapGesture = new TapGestureRecognizer();
        tapGesture.Tapped += (s, e) => 
        { 
            this.IsOpen = !this.IsOpen; 
        };

        _mainFabContainer.GestureRecognizers.Add(tapGesture);

        //_container = new Grid();

        //// Sub-fabs go in the back
        //_subFabContainer = new Grid { HorizontalOptions = LayoutOptions.Center, VerticalOptions = LayoutOptions.Center };

        //// Main fab goes in the front
        //_mainFabContainer = new ContentView { HorizontalOptions = LayoutOptions.Center, VerticalOptions = LayoutOptions.Center };

        //_container.Children.Add(_subFabContainer);
        //_container.Children.Add(_mainFabContainer);
        //this.Content = _container;

        //SubFabs.CollectionChanged += OnSubFabsChanged;

        //// Auto-toggle when clicking the main FAB area
        //var tapGesture = new TapGestureRecognizer();
        //tapGesture.Tapped += (s, e) => { this.IsOpen = !this.IsOpen; };
        //_mainFabContainer.GestureRecognizers.Add(tapGesture);
    }

    private void OnMainFabChanged(View newMainFab)
    {
        _mainFabContainer.Content = newMainFab;
        if (newMainFab != null)
        {
            newMainFab.InputTransparent = true; // Let the container handle the click to toggle!
        }
    }

    private void OnSubFabsChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (e.OldItems != null)
        {
            foreach (View item in e.OldItems)
            {
                this.Children.Remove(item);
                _itemDataMap.Remove(item);
            }
        }

        if (e.NewItems != null)
        {
            foreach (View item in e.NewItems)
            {
                item.Opacity = 0;
                item.InputTransparent = true;
                item.HorizontalOptions = LayoutOptions.Center;
                item.VerticalOptions = LayoutOptions.Center;

                Grid.SetRow(item, 1);
                Grid.SetColumn(item, 1);

                // Keep SubFabs behind _mainFabContainer
                int mainIndex = this.Children.IndexOf(_mainFabContainer);
                this.Children.Insert(mainIndex >= 0 ? mainIndex : this.Children.Count, item);

                if (_wiredViews.Add(item))
                {
                    WireUpSubItemClick(item);
                }
            }
        }
    }
    void IItemsSourceElement.OnItemsSourceCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (e.Action == NotifyCollectionChangedAction.Reset)
        {
            this.SubFabs.Clear();
            return;
        }

        if (e.OldItems != null)
        {
            for (int i = 0; i < e.OldItems.Count; i++)
            {
                if (e.OldStartingIndex < this.SubFabs.Count)
                    this.SubFabs.RemoveAt(e.OldStartingIndex);
            }
        }

        if (e.NewItems != null)
        {
            var index = e.NewStartingIndex;
            foreach (var item in e.NewItems)
            {
                View? visual = null;

                // 1. If user provided an ItemTemplate, use it!
                if (this.ItemTemplate != null)
                {
                    visual = this.ItemTemplate.CreateContent() as View;
                    if (visual != null)
                        visual.BindingContext = item;
                }
                // 2. If it's already a View
                else if (item is View v)
                {
                    visual = v;
                }
                // 3. Fallback: Automatically create a Button/FAB for strings or objects!
                else if (item != null)
                {
                    string text = string.Empty;
                    string icon = string.Empty;

                    if (!string.IsNullOrEmpty(this.DisplayMemberPath))
                    {
                        var prop = item.GetType().GetProperty(this.DisplayMemberPath);
                        text = prop?.GetValue(item)?.ToString() ?? item.ToString() ?? "";
                    }
                    else
                    {
                        text = item.ToString() ?? "";
                    }

                    if (!string.IsNullOrEmpty(this.IconMemberPath))
                    {
                        var iconProp = item.GetType().GetProperty(this.IconMemberPath);
                        icon = iconProp?.GetValue(item)?.ToString() ?? "";
                    }

                    // Pre-made mini button
                    var autoBtn = new Button
                    {
                        Text = text,
                        IconData = icon,
                        HeightRequest = 40,
                        CornerRadius = 20,
                        BindingContext = item
                    };

                    visual = autoBtn;
                }

                if (visual != null)
                {
                    _itemDataMap[visual] = item;
                    this.SubFabs.Insert(index, visual);
                    index++;
                    
                }
            }
        }
    }
    private void WireUpSubItemClick(View visual)
    {
        if (visual is TouchGraphicsView tgv)
            tgv.Clicked += (s, e) => HandleItemExecution(visual);
        else if (visual is Microsoft.Maui.Controls.Button btn)
            btn.Clicked += (s, e) => HandleItemExecution(visual);
        else
        {
            var tap = new TapGestureRecognizer();
            tap.Tapped += (s, e) => HandleItemExecution(visual);
            visual.GestureRecognizers.Add(tap);
        }
    }

    private void HandleItemExecution(View visual)
    {
        object? rawItem = _itemDataMap.TryGetValue(visual, out var mapped)
            ? mapped
            : visual.BindingContext;

        ItemClicked?.Invoke(this, new GooeyItemClickedEventArgs(rawItem, visual));

        if (ItemCommand?.CanExecute(rawItem) is true)
            ItemCommand.Execute(rawItem);

        if (AutoCloseOnItemClick)
            this.IsOpen = false;
    }

    private (double X, double Y) GetTargetOffset(int index, int count, double totalArcRadians, double angleStep)
    {
        double linearOffset = (index + 1) * (this.Distance + this.ItemSpacing);

        switch (Placement)
        {
            case GooeyPlacement.Up: return (0, -linearOffset);
            case GooeyPlacement.Down: return (0, linearOffset);
            case GooeyPlacement.Left: return (-linearOffset, 0);
            case GooeyPlacement.Right: return (linearOffset, 0);
            default:
                double angle = count > 1 ? index * angleStep : (totalArcRadians / 2.0);
                double rawX = this.Distance * Math.Cos(angle);
                double rawY = this.Distance * Math.Sin(angle);

                return Placement switch
                {
                    GooeyPlacement.TopLeft => (-rawX, -rawY),
                    GooeyPlacement.TopRight => (rawX, -rawY),
                    GooeyPlacement.BottomLeft => (-rawX, rawY),
                    GooeyPlacement.BottomRight => (rawX, rawY),
                    _ => (0, 0)
                };
        }
    }

    private void UpdateHitBounds(double reachLeft, double reachRight, double reachTop, double reachBottom)
    {
        switch (HorizontalOptions.Alignment)
        {
            case LayoutAlignment.End:
                ColumnDefinitions[0].Width = reachLeft;
                ColumnDefinitions[2].Width = 0;
                break;
            case LayoutAlignment.Start:
                ColumnDefinitions[0].Width = 0;
                ColumnDefinitions[2].Width = reachRight;
                break;
            case LayoutAlignment.Center:
                double symH = Math.Max(reachLeft, reachRight);
                ColumnDefinitions[0].Width = symH;
                ColumnDefinitions[2].Width = symH;
                break;
            case LayoutAlignment.Fill:
                ColumnDefinitions[0].Width = GridLength.Star;
                ColumnDefinitions[2].Width = GridLength.Star;
                break;
        }

        switch (VerticalOptions.Alignment)
        {
            case LayoutAlignment.End:
                RowDefinitions[0].Height = reachTop;
                RowDefinitions[2].Height = 0;
                break;
            case LayoutAlignment.Start:
                RowDefinitions[0].Height = 0;
                RowDefinitions[2].Height = reachBottom;
                break;
            case LayoutAlignment.Center:
                double symV = Math.Max(reachTop, reachBottom);
                RowDefinitions[0].Height = symV;
                RowDefinitions[2].Height = symV;
                break;
            case LayoutAlignment.Fill:
                RowDefinitions[0].Height = GridLength.Star;
                RowDefinitions[2].Height = GridLength.Star;
                break;
        }
    }

    private async void AnimateSubFabsAsync(bool isOpen)
    {
        int version = ++_animationVersion;
        int count = SubFabs.Count;
        if (count == 0)
        {
            if (!isOpen) UpdateHitBounds(0, 0, 0, 0);
            return;
        }

        if (isOpen) Opening?.Invoke(this, EventArgs.Empty);
        else Closing?.Invoke(this, EventArgs.Empty);

        if (this.RotateMainFabOnOpen && this.MainFab != null)
        {
            _ = this.MainFab.RotateToAsync(isOpen ? 45 : 0, 250, Easing.CubicOut);
        }

        double totalArcRadians = Math.PI * (this.ArcAngle / 180.0);
        double angleStep = count > 1 ? totalArcRadians / (count - 1) : 0;

        // Expand hit-testing bounds BEFORE animating open
        if (isOpen)
        {
            double reachLeft = 0, reachRight = 0, reachTop = 0, reachBottom = 0;
            for (int i = 0; i < count; i++)
            {
                var (tx, ty) = GetTargetOffset(i, count, totalArcRadians, angleStep);
                reachLeft = Math.Max(reachLeft, -tx);
                reachRight = Math.Max(reachRight, tx);
                reachTop = Math.Max(reachTop, -ty);
                reachBottom = Math.Max(reachBottom, ty);
            }
            UpdateHitBounds(reachLeft, reachRight, reachTop, reachBottom);
        }

        var tasks = new List<Task>();

        for (int i = 0; i < count; i++)
        {
            var child = SubFabs[i];
            child.CancelAnimations();

            if (isOpen)
            {
                child.InputTransparent = false;
                var (targetX, targetY) = GetTargetOffset(i, count, totalArcRadians, angleStep);
                int delay = i * 25;

                tasks.Add(AnimateOpenChildAsync(child, targetX, targetY, delay));
            }
            else
            {
                child.InputTransparent = true;
                tasks.Add(child.FadeToAsync(0, 250));
                tasks.Add(child.TranslateToAsync(0, 0, 300, Easing.SpringIn));
            }
        }

        await Task.WhenAll(tasks);

        // Collapse bounds AFTER closing animation finishes (if not re-opened mid-flight)
        if (!isOpen && version == _animationVersion)
        {
            UpdateHitBounds(0, 0, 0, 0);
        }

        if (isOpen) Opened?.Invoke(this, EventArgs.Empty);
        else Closed?.Invoke(this, EventArgs.Empty);
    }

    private static async Task AnimateOpenChildAsync(View child, double targetX, double targetY, int delay)
    {
        if (delay > 0) await Task.Delay(delay);
        _ = child.FadeToAsync(1, 180);
        await child.TranslateToAsync(targetX, targetY, 450, Easing.SpringOut);
    }
}
