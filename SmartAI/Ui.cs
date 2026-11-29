using Microsoft.Maui.Controls.Shapes;

namespace SmartAI;

/// <summary>Màu + thành phần giao diện dùng chung (màn hình đăng nhập máy chủ, tài khoản SmartAI, cập nhật).</summary>
public static class Ui
{
    public static readonly Color Primary = Color.FromArgb("#2F6BFF");
    public static readonly Color Cyan = Color.FromArgb("#22D3EE");
    public static readonly Color Text = Color.FromArgb("#EAF1FF");
    public static readonly Color Muted = Color.FromArgb("#8FA3C8");
    public static readonly Color Card = Color.FromArgb("#0F2150");
    public static readonly Color FieldBg = Color.FromArgb("#0A1838");
    public static readonly Color FieldStroke = Color.FromArgb("#2A3E6E");
    public static readonly Color Danger = Color.FromArgb("#EF4444");
    public static readonly Color ErrorText = Color.FromArgb("#FCA5A5");
    public static readonly Color OkText = Color.FromArgb("#86EFAC");
    public static readonly Color Link = Color.FromArgb("#60A5FA");

    public static Brush PageBrush => new LinearGradientBrush(new GradientStopCollection
    {
        new(Color.FromArgb("#0D2152"), 0), new(Color.FromArgb("#071330"), 0.55f), new(Color.FromArgb("#050C22"), 1),
    }, new Point(0, 0), new Point(0.4, 1));

    public static Brush MainBrush => new LinearGradientBrush(new GradientStopCollection
    {
        new(Cyan, 0), new(Primary, 1),
    }, new Point(0, 0), new Point(1, 1));

    /// <summary>Chuẩn bị trang: nền xanh đậm, không thanh điều hướng, tránh tai thỏ (iPhone).</summary>
    public static void Setup(ContentPage p)
    {
        p.BackgroundColor = App.Bg;
        p.Background = PageBrush;
        NavigationPage.SetHasNavigationBar(p, false);
        Shell.SetNavBarIsVisible(p, false);
        Microsoft.Maui.Controls.PlatformConfiguration.iOSSpecific.Page.SetUseSafeArea(p, true);
    }

    /// <summary>Ô nhập trần (khung do Field vẽ).</summary>
    public static Entry Input(string placeholder = "", Keyboard? kb = null, bool password = false, string? text = null) => new()
    {
        Text = text, Placeholder = placeholder, Keyboard = kb ?? Keyboard.Default, IsPassword = password, TextColor = Text,
        PlaceholderColor = Color.FromArgb("#5F7299"), BackgroundColor = Colors.Transparent, HeightRequest = 50, FontSize = 16,
        IsSpellCheckEnabled = false, IsTextPredictionEnabled = false, VerticalOptions = LayoutOptions.Center,
    };

    /// <summary>Khung bo tròn chứa ô nhập (+ phần bên phải tuỳ chọn: nút hiện mật khẩu, "Lấy mã"...).</summary>
    public static Border Box(View entry, View? trailing = null)
    {
        var g = new Grid { ColumnDefinitions = { new(GridLength.Star), new(GridLength.Auto) }, ColumnSpacing = 6 };
        g.Add(entry, 0, 0);
        if (trailing != null) g.Add(trailing, 1, 0);
        return new Border
        {
            BackgroundColor = FieldBg, Stroke = FieldStroke, StrokeThickness = 1, StrokeShape = new RoundRectangle { CornerRadius = 14 },
            Padding = new Thickness(14, 0, trailing == null ? 14 : 4, 0), MinimumHeightRequest = 52, Content = g,
        };
    }

    /// <summary>Nhãn + ô nhập trong khung.</summary>
    public static View Field(string label, View entry, View? trailing = null) => Stack(6, Caption(label), Box(entry, trailing));

    /// <summary>Nút "Hiện / Ẩn" mật khẩu cho một hoặc nhiều ô.</summary>
    public static Button Eye(params Entry[] entries)
    {
        var b = new Button { Text = "Hiện", FontSize = 13, TextColor = Muted, BackgroundColor = Colors.Transparent, Padding = new Thickness(10, 0), HeightRequest = 44, MinimumWidthRequest = 56 };
        b.Clicked += (_, _) =>
        {
            var show = entries.Length > 0 && entries[0].IsPassword;
            foreach (var e in entries) e.IsPassword = !show;
            b.Text = show ? "Ẩn" : "Hiện";
        };
        return b;
    }

    public static Label Caption(string text) => new() { Text = text, TextColor = Muted, FontSize = 13, FontAttributes = FontAttributes.Bold };
    public static Label Note(string text = "") => new() { Text = text, TextColor = Muted, FontSize = 12, IsVisible = text.Length > 0 };
    public static Label Error() => new() { TextColor = ErrorText, FontSize = 13, IsVisible = false };
    public static Label Info() => new() { TextColor = OkText, FontSize = 13, IsVisible = false };

    public static Button Main(string text, Color? bg = null)
    {
        var b = new Button
        {
            Text = text, TextColor = Colors.White, FontAttributes = FontAttributes.Bold, FontSize = 17, CornerRadius = 16, HeightRequest = 54,
        };
        if (bg != null) b.BackgroundColor = bg; else b.Background = MainBrush;
        return b;
    }

    public static Button Second(string text) => new()
    {
        Text = text, BackgroundColor = Color.FromArgb("#162C60"), TextColor = Colors.White, CornerRadius = 14, HeightRequest = 48, FontSize = 15,
    };

    public static Button LinkButton(string text, double size = 14) => new()
    {
        Text = text, BackgroundColor = Colors.Transparent, TextColor = Link, FontSize = size, Padding = new Thickness(6, 0), HeightRequest = 40,
    };

    public static Border CardOf(View content) => new()
    {
        BackgroundColor = Color.FromArgb("#CC0F2150"), StrokeThickness = 1, Stroke = Color.FromArgb("#22FFFFFF"),
        StrokeShape = new RoundRectangle { CornerRadius = 22 }, Padding = new Thickness(20, 22), Content = content,
    };

    /// <summary>Logo ngôi nhà SmartAI (Resources/Images/logo.svg).</summary>
    public static View Logo(double size = 92) => new Border
    {
        WidthRequest = size, HeightRequest = size, HorizontalOptions = LayoutOptions.Center, StrokeThickness = 0, Padding = 0,
        StrokeShape = new RoundRectangle { CornerRadius = size * 0.24 }, BackgroundColor = Color.FromArgb("#0B1C45"),
        Shadow = new Shadow { Brush = new SolidColorBrush(Color.FromArgb("#802F6BFF")), Radius = 24, Offset = new Point(0, 6), Opacity = 0.6f },
        Content = new Image { Source = "logo.png", Aspect = Aspect.AspectFit, WidthRequest = size, HeightRequest = size },
    };

    /// <summary>Logo + "SmartAI" + dòng phụ.</summary>
    public static View Brand(string subtitle) => Stack(6,
        Logo(),
        new Label { Text = "SmartAI", FontSize = 32, FontAttributes = FontAttributes.Bold, TextColor = Colors.White, HorizontalOptions = LayoutOptions.Center, Margin = new Thickness(0, 10, 0, 0) },
        new Label { Text = subtitle, FontSize = 15, TextColor = Muted, HorizontalOptions = LayoutOptions.Center, HorizontalTextAlignment = TextAlignment.Center });

    public static Label Title(string text, double size = 26) => new() { Text = text, FontSize = size, FontAttributes = FontAttributes.Bold, TextColor = Colors.White };

    /// <summary>Chân trang: phiên bản đang chạy (bấm để kiểm tra cập nhật).</summary>
    public static View Footer(Func<Page> back)
    {
        var l = new Label
        {
            Text = $"SmartAI {Updater.CurrentVersion}  ·  Kiểm tra cập nhật", TextColor = Color.FromArgb("#5F7299"), FontSize = 12,
            HorizontalOptions = LayoutOptions.Center, Padding = new Thickness(10, 8),
        };
        var tap = new TapGestureRecognizer();
        tap.Tapped += (_, _) => App.Show(new UpdatePage(back));
        l.GestureRecognizers.Add(tap);
        return l;
    }

    /// <summary>Thanh trên cùng: nút ← + tiêu đề (+ nút phải tuỳ chọn).</summary>
    public static Grid TopBar(string title, Action? back, View? right = null)
    {
        var g = new Grid { ColumnDefinitions = { new(GridLength.Auto), new(GridLength.Star), new(GridLength.Auto) }, ColumnSpacing = 10, Margin = new Thickness(0, 0, 0, 8) };
        if (back != null)
        {
            var b = new Button { Text = "←", FontSize = 22, WidthRequest = 44, HeightRequest = 44, CornerRadius = 22, Padding = 0, BackgroundColor = Color.FromArgb("#162C60"), TextColor = Colors.White };
            b.Clicked += (_, _) => back();
            g.Add(b, 0, 0);
        }
        g.Add(new Label { Text = title, FontSize = 22, FontAttributes = FontAttributes.Bold, TextColor = Colors.White, VerticalOptions = LayoutOptions.Center }, 1, 0);
        if (right != null) g.Add(right, 2, 0);
        return g;
    }

    public static ScrollView Screen(params View[] children) => Screen(new Thickness(22, 36, 22, 24), children);

    public static ScrollView Screen(Thickness padding, params View[] children)
    {
        var v = new VerticalStackLayout { Padding = padding, Spacing = 14, MaximumWidthRequest = 520 };
        foreach (var c in children) v.Children.Add(c);
        return new ScrollView { Content = v };
    }

    public static VerticalStackLayout Stack(double spacing, params View[] children)
    {
        var v = new VerticalStackLayout { Spacing = spacing };
        foreach (var c in children) v.Children.Add(c);
        return v;
    }

    /// <summary>Thanh chọn dạng viên thuốc (vd. Số điện thoại | Email).</summary>
    public static Border Tabs((string key, string label)[] items, Func<string> current, Action<string> pick, List<Button> buttons)
    {
        var seg = new Grid { ColumnSpacing = 4 };
        for (int i = 0; i < items.Length; i++)
        {
            seg.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
            var (key, label) = items[i];
            var b = new Button { Text = label, CornerRadius = 12, HeightRequest = 42, FontSize = 15, ClassId = key, Padding = 0 };
            b.Clicked += (_, _) => { pick(key); Paint(buttons, current()); };
            buttons.Add(b);
            seg.Add(b, i, 0);
        }
        Paint(buttons, current());
        return new Border
        {
            BackgroundColor = FieldBg, Stroke = FieldStroke, StrokeThickness = 1, StrokeShape = new RoundRectangle { CornerRadius = 15 }, Padding = 3, Content = seg,
        };
    }

    public static void Paint(List<Button> buttons, string current)
    {
        foreach (var b in buttons)
        {
            var on = b.ClassId == current;
            if (on) b.Background = MainBrush; else { b.Background = null; b.BackgroundColor = Colors.Transparent; }
            b.TextColor = on ? Colors.White : Muted;
            b.FontAttributes = on ? FontAttributes.Bold : FontAttributes.None;
        }
    }

    /// <summary>Chạy thao tác với nút bận (chống bấm 2 lần) + hiện lỗi.</summary>
    public static async Task Busy(Button b, string busyText, Label error, Func<Task> work)
    {
        if (!b.IsEnabled) return;
        string old = b.Text;
        b.IsEnabled = false; b.Text = busyText; error.IsVisible = false;
        try { await work(); }
        catch (Exception ex) { error.Text = ex.Message; error.IsVisible = true; }
        finally { b.IsEnabled = true; b.Text = old; }
    }

    public static View Col(View v, int col) { Grid.SetColumn(v, col); return v; }
}
