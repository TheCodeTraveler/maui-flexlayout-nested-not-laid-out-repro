# .NET MAUI: a nested FlexLayout is not laid out again when its content changes (Android)

Put a `FlexLayout` inside another `FlexLayout`. On Android, a longer `Label` text stays cut off and a view that is added later never appears.
Some nested layouts are not drawn at all.

On Android and iOS, a nested layout with a size also loses its background and its taps.

Issue: [dotnet/maui#42320](https://github.com/dotnet/maui/issues/42320)

.NET MAUI 11.0.20, .NET SDK 11.0.100, workload set 11.0.100.1.

## Run it

```sh
./run.sh android   # needs a running emulator
./run.sh ios       # needs a booted iOS simulator (macOS, Xcode 27.2)
```

The script builds the app, starts it, takes a screenshot and compares the rows.
It exits with 0 when the wrong rows are exactly the ones in the table. So a green Android run means **the bug is there**.

## The code

```xaml
<FlexLayout HeightRequest="40">
    <BoxView Color="Gray" WidthRequest="60" HeightRequest="40" />
    <FlexLayout FlexLayout.Grow="1">
        <Label x:Name="StatusLabel" Text="Loading" />
    </FlexLayout>
</FlexLayout>
```

```csharp
StatusLabel.Text = "Here is the text from the server"; // later, for example after a web request
```

## Result

Every row has a control row with the same content, where the nested `FlexLayout` is inside a `Grid`. All control rows are right.

| Row | Nested FlexLayout | Android 11.0.20 | iOS 11.0.20 |
|---|---|---|---|
| `text` | `Grow="1"`, the text of its `Label` changes after 2 seconds | **text cut off** | right |
| `tag` | `Grow="1"`, a second view is added after 2 seconds | **new view missing** | right |
| `first` | 40x40 with `Start` options, first child | **not drawn** | right |
| `absolute-code` | no size, `Position` set to `Absolute` after it was added | **not drawn** | right |
| `absolute-xaml` | no size, `Position="Absolute"` in XAML | drawn, but see below | drawn, but see below |
| `button` | 120x40 with `Start` options, a background and a `Button` | **no background, the tap is lost** | **no background, the tap is lost** |

The tap in the `button` row: on Android, the app sends a touch to its window. An iOS app cannot do that, so it asks iOS with `HitTest` which view gets a touch there.

`absolute-xaml` is drawn in 11.0.20 only because `Position` is ignored there
([dotnet/maui#42256](https://github.com/dotnet/maui/issues/42256)).
[dotnet/maui#42263](https://github.com/dotnet/maui/pull/42263) fixes that on the `net11` branch, not released yet.
With a source build of `net11` at `9049cf504bfd38200ad621f1d4319b1e1cc0891a`, that row is **not drawn** on Android either.

| Android, 11.0.20 | iOS, 11.0.20 | Android, `net11` source build | Android, `net11` with the fix |
|---|---|---|---|
| ![Android](pictures/android-11.0.20.png) | ![iOS](pictures/ios-11.0.20.png) | ![Android net11](pictures/android-net11-9049cf50.png) | ![Android with the fix](pictures/android-net11-with-fix.png) |

The two `net11` runs were made locally. CI here tests the released package only.

## Cause

A `FlexLayout` never measures a `FlexLayout` inside it.

- **Android** calls `onLayout` only when the bounds of a view change, or after a measure.
  So when the nested layout keeps its bounds, its children are not arranged again.
- **All platforms:** its `DesiredSize` stays 0x0. With `WidthRequest` and `HeightRequest` set, its frame is 0x0 too.

## Fix

[fix.diff](fix.diff) measures the nested layouts after the flex layout pass. It is made for `net11`.
With it, all rows are the same as their control rows, on Android and iOS.

## Workaround

Put the nested `FlexLayout` in a `Grid`. Set `FlexLayout.Grow`, sizes and options on the `Grid`.

```xaml
<FlexLayout HeightRequest="40">
    <BoxView Color="Gray" WidthRequest="60" HeightRequest="40" />
    <Grid FlexLayout.Grow="1">
        <FlexLayout>
            <Label x:Name="StatusLabel" Text="Loading" />
        </FlexLayout>
    </Grid>
</FlexLayout>
```

For an `Absolute` layout on top of a row, put the row and the layout in the same `Grid` cell.
