namespace NestedFlexRepro;

static class Tap
{
#if ANDROID
	// Sends a real touch to the window, so Android decides which view gets it
	public static void MiddleOf(Button button, string name)
	{
		if (button.Handler?.PlatformView is not Android.Views.View view || Platform.CurrentActivity?.Window?.DecorView is not Android.Views.View window)
			return;

		var location = new int[2];
		view.GetLocationInWindow(location);
		var x = location[0] + view.Width / 2f;
		var y = location[1] + view.Height / 2f;
		var time = Android.OS.SystemClock.UptimeMillis();

		using var down = Android.Views.MotionEvent.Obtain(time, time, Android.Views.MotionEventActions.Down, x, y, 0);
		using var up = Android.Views.MotionEvent.Obtain(time, time + 50, Android.Views.MotionEventActions.Up, x, y, 0);
		window.DispatchTouchEvent(down);
		window.DispatchTouchEvent(up);
	}
#elif IOS
	// iOS apps cannot create touches, so ask iOS which view would get one
	public static void MiddleOf(Button button, string name)
	{
		if (button.Handler?.PlatformView is not UIKit.UIView view || view.Window is not UIKit.UIWindow window)
			return;

		var middle = view.ConvertPointToView(new CoreGraphics.CGPoint(view.Bounds.Width / 2, view.Bounds.Height / 2), window);
		if (window.HitTest(middle, null) == view)
			Console.WriteLine($"REPRO CLICKED {name}");
	}
#endif
}
