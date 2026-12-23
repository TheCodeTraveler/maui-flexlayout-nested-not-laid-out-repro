# .NET MAUI: a nested FlexLayout with a 0x0 frame at (0,0) is not drawn on Android

On Android, everything inside the nested `FlexLayout` is missing. iOS draws it.

.NET MAUI 11.0.20, .NET SDK 11.0.100, workload set 11.0.100.1.

## Run it

```sh
./run.sh android   # needs a running emulator
./run.sh ios       # needs a booted iOS simulator (macOS, Xcode 27.2)
```

Each run builds the app, takes a screenshot, and checks the pixels of every badge and the size of its platform view.
It exits with 0 when the result matches the table. So a green Android run means **the bug is there**.

## The code

```csharp
var row = new FlexLayout
{
    HeightRequest = 60,
    Children =
    {
        new FlexLayout
        {
            WidthRequest = 40,
            HeightRequest = 40,
            HorizontalOptions = LayoutOptions.Start,
            VerticalOptions = LayoutOptions.Start,
            Children = { badge }
        },
        otherView
    }
};
```

## Result

Each row of the app holds one nested `FlexLayout` with a colored badge.

| Row | Nested FlexLayout | Android | iOS |
|---|---|---|---|
| A | 40x40, Start options, first child | **not drawn** | drawn |
| B | same, second child (control) | drawn | drawn |
| C | 40x40, default options, first child (control) | drawn, off center | drawn, off center |
| D | `Position="Absolute"`, no size, set in an initializer | drawn | drawn |
| E | same, set in XAML | drawn | drawn |
| F | `Position="Absolute"`, no size, set after adding | **not drawn** | drawn |
| G | row A plus `Measure()` on the Android view (workaround) | drawn | drawn |

In 11.0.20, rows D and E are drawn only because `Position` is ignored when it is set before the layout has a parent
([dotnet/maui#42256](https://github.com/dotnet/maui/issues/42256)).
[dotnet/maui#42263](https://github.com/dotnet/maui/pull/42263) fixes that on the `net11` branch, not released yet.
With a source build of `net11` at `9049cf504bfd38200ad621f1d4319b1e1cc0891a`, **rows D and E are not drawn either** on Android.
That run was made locally. CI here tests the released package only.

## Screenshots

| Android (.NET MAUI 11.0.20) | iOS (.NET MAUI 11.0.20) | Android (`net11` source build) |
|---|---|---|
| ![Android](pictures/android-11.0.20.png) | ![iOS](pictures/ios-11.0.20.png) | ![Android net11](pictures/android-net11-9049cf50.png) |

## Cause

1. A nested `FlexLayout` is never measured. It joins the parent's layout tree without the callback that measures other children
   ([FlexLayout.cs L519-L521](https://github.com/dotnet/maui/blob/4858add2c0fdb0fc6ccfff39ee2dfde40b61e78d/src/Controls/src/Core/Layout/FlexLayout.cs#L519-L521)).
2. So its `DesiredSize` is 0x0, and that becomes the size of its frame, even with `WidthRequest = 40`
   ([LayoutExtensions.cs L39-L64](https://github.com/dotnet/maui/blob/4858add2c0fdb0fc6ccfff39ee2dfde40b61e78d/src/Core/src/Layouts/LayoutExtensions.cs#L39-L64)).
   This happens on iOS too.
3. A new Android view already has the bounds (0,0,0,0). MAUI calls only `layout()`
   ([ViewHandlerExtensions.Android.cs L131](https://github.com/dotnet/maui/blob/4858add2c0fdb0fc6ccfff39ee2dfde40b61e78d/src/Core/src/Handlers/ViewHandlerExtensions.Android.cs#L131)).
4. Android's `View.layout()` calls `onLayout` only when the bounds changed, or after `measure()`
   ([View.java](https://android.googlesource.com/platform/frameworks/base/+/99b01a65cc4c104933788b3143285ab6bae65827/core/java/android/view/View.java#25622)).
5. Neither is true, so `onLayout` does not run and the children are never arranged
   ([LayoutViewGroup.cs L138-L159](https://github.com/dotnet/maui/blob/4858add2c0fdb0fc6ccfff39ee2dfde40b61e78d/src/Core/src/Platform/Android/LayoutViewGroup.cs#L138-L159)).

The same code is on `main` (`1f57b60b9f094b417877b84e8d292f84eef6b44a`), read from source only; `main` needs .NET 12, so it was not run.

Row G supports this: its only difference from row A is one `measure()` call, and the badge appears.

## Possible fix

Not tested. Measure a nested `FlexLayout` before arranging it, so it gets its real frame.
To cover the no-size case (rows D to F) too, the Android layout view also needs its first `onLayout` when the frame is (0,0,0,0).

## Workaround

```csharp
#if ANDROID
nested.HandlerChanged += (_, _) =>
{
    if (nested.Handler?.PlatformView is Android.Views.View platformView)
        platformView.Measure(0, 0);
};
#endif
```
