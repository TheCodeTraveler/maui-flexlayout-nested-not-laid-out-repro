namespace NestedFlexRepro;

public class MainPage : ContentPage
{
	readonly VerticalStackLayout page = new() { Padding = new Thickness(20, 60, 20, 20), Spacing = 6 };
	readonly List<(string Name, FlexLayout Outer, FlexLayout Nested, BoxView Badge)> rows = [];

	public MainPage()
	{
		BackgroundColor = Colors.White;

		AddSizedFirstChild();
		AddSizedSecondChild();
		AddSizedDefaultOptions();
		AddAbsoluteFromInitializer();
		AddAbsoluteFromXaml();
		AddAbsoluteSetAfterAdding();
		AddSizedFirstChildMeasuredOnAndroid();

		Content = page;
		Loaded += async (_, _) =>
		{
			await Task.Delay(TimeSpan.FromSeconds(3));
			Report();
		};
	}

	static BoxView CreateBadge(string color) => new() { Color = Color.FromArgb(color), WidthRequest = 40, HeightRequest = 40 };

	static BoxView CreateBox() => new() { Color = Color.FromArgb("#606060"), WidthRequest = 60, HeightRequest = 60 };

	static FlexLayout CreateSizedLayout(BoxView badge) => new()
	{
		WidthRequest = 40,
		HeightRequest = 40,
		HorizontalOptions = LayoutOptions.Start,
		VerticalOptions = LayoutOptions.Start,
		Children = { badge }
	};

	static FlexLayout CreateRow(params View[] children)
	{
		var row = new FlexLayout { HeightRequest = 60, BackgroundColor = Color.FromArgb("#E0E0E0") };
		foreach (var child in children)
			row.Children.Add(child);

		return row;
	}

	void AddSizedFirstChild()
	{
		var badge = CreateBadge("#FF00FF");
		var nested = CreateSizedLayout(badge);
		AddRow("A", "40x40 + Start, first child", CreateRow(nested, CreateBox()), nested, badge);
	}

	void AddSizedSecondChild()
	{
		var badge = CreateBadge("#00FF00");
		var nested = CreateSizedLayout(badge);
		AddRow("B", "40x40 + Start, second child", CreateRow(CreateBox(), nested), nested, badge);
	}

	void AddSizedDefaultOptions()
	{
		var badge = CreateBadge("#FF8000");
		var nested = new FlexLayout { WidthRequest = 40, HeightRequest = 40, Children = { badge } };
		AddRow("C", "40x40, default options, first child", CreateRow(nested, CreateBox()), nested, badge);
	}

	void AddAbsoluteFromInitializer()
	{
		var badge = CreateBadge("#00FFFF");
		var nested = new FlexLayout { Position = Microsoft.Maui.Layouts.FlexPosition.Absolute, Children = { badge } };
		AddRow("D", "Absolute, no size, initializer", CreateRow(CreateBox(), nested), nested, badge);
	}

	void AddAbsoluteFromXaml()
	{
		var row = new XamlRow();
		AddRow("E", "Absolute, no size, XAML", row, row.NestedLayout, row.NestedBadge);
	}

	void AddAbsoluteSetAfterAdding()
	{
		var badge = CreateBadge("#8000FF");
		var nested = new FlexLayout { Children = { badge } };
		var row = CreateRow(CreateBox(), nested);
		nested.Position = Microsoft.Maui.Layouts.FlexPosition.Absolute;
		AddRow("F", "Absolute, no size, set after adding", row, nested, badge);
	}

	void AddSizedFirstChildMeasuredOnAndroid()
	{
		var badge = CreateBadge("#FF0000");
		var nested = CreateSizedLayout(badge);
#if ANDROID
		// Measuring makes Android call onLayout even when the frame equals the initial bounds
		nested.HandlerChanged += (_, _) =>
		{
			if (nested.Handler?.PlatformView is Android.Views.View platformView)
				platformView.Measure(0, 0);
		};
#endif
		AddRow("G", "row A + Measure() on Android", CreateRow(nested, CreateBox()), nested, badge);
	}

	void AddRow(string name, string description, FlexLayout row, FlexLayout nested, BoxView badge)
	{
		page.Children.Add(new Label { Text = $"{name}: {description}", FontSize = 12, TextColor = Colors.Black });
		page.Children.Add(row);
		rows.Add((name, row, nested, badge));
	}

	void Report()
	{
		var version = typeof(FlexLayout).Assembly.GetCustomAttributes(false).OfType<System.Reflection.AssemblyInformationalVersionAttribute>().Single().InformationalVersion;
		Console.WriteLine($"REPRO VERSION {version}");

		foreach (var (name, row, nested, badge) in rows)
			Console.WriteLine($"REPRO ROW {name} nestedFlexFrame={Describe(row.GetFlexFrame(nested))} nestedFrame={Describe(nested.Frame)} badgeFrame={Describe(badge.Frame)} nestedPlatform={DescribePlatform(nested)} badgePlatform={DescribePlatform(badge)}");

		Console.WriteLine("REPRO DONE");
	}

	static string Describe(Rect rect) => FormattableString.Invariant($"({rect.X:0.#},{rect.Y:0.#},{rect.Width:0.#}x{rect.Height:0.#})");

	static string DescribePlatform(View view)
	{
#if ANDROID
		return view.Handler?.PlatformView is Android.Views.View platformView
			? FormattableString.Invariant($"{platformView.Width}x{platformView.Height},laidOut={platformView.IsLaidOut}")
			: "none";
#elif IOS
		return view.Handler?.PlatformView is UIKit.UIView platformView
			? FormattableString.Invariant($"{(double)platformView.Bounds.Width:0.#}x{(double)platformView.Bounds.Height:0.#}")
			: "none";
#endif
	}
}
