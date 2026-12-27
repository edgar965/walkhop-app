using Foundation;
using UIKit;

namespace WalkHop;

[Register("AppDelegate")]
public class AppDelegate : MauiUIApplicationDelegate
{
	protected override MauiApp CreateMauiApp() => MauiProgram.CreateMauiApp();

	// Deep-Links (walkhop://g/<code>) kommen über SceneDelegate, nicht mehr über OpenUrl hier.
}
