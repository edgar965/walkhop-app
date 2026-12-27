using Foundation;
using UIKit;

namespace WalkHop;

/// <summary>UIScene-Startablauf: Apps, die mit Xcode 27 gebaut sind, starten unter iOS 27 nur noch damit.
/// Das Fenster legt die Basisklasse an. Name und Konfiguration stehen in der Info.plist
/// (<c>UIApplicationSceneManifest</c>) und müssen dazu passen.
///
/// Custom-Scheme-Deep-Link <c>walkhop://g/&lt;code&gt;</c>: Mit Scenes ruft iOS <c>AppDelegate.OpenUrl</c>
/// nicht mehr auf. Kaltstart kommt über <see cref="WillConnect"/>, Warmstart über <see cref="OpenUrl"/>.</summary>
[Register("SceneDelegate")]
public class SceneDelegate : MauiUISceneDelegate
{
	public override void WillConnect(UIScene scene, UISceneSession session, UISceneConnectionOptions connectionOptions)
	{
		base.WillConnect(scene, session, connectionOptions);
		LinksBehandeln(connectionOptions.UrlContexts);
	}

	public override bool OpenUrl(UIScene scene, NSSet<UIOpenUrlContext> urlContexts)
	{
		bool vonBasis = base.OpenUrl(scene, urlContexts);
		return LinksBehandeln(urlContexts) || vonBasis;
	}

	// Beim normalen Start ohne Link kann die Menge null sein, auch wenn die Bindung das nicht so ausweist.
	private static bool LinksBehandeln(NSSet<UIOpenUrlContext>? kontexte)
	{
		if (kontexte is null) return false;
		bool behandelt = false;
		foreach (var kontext in kontexte)
		{
			var s = kontext.Url?.AbsoluteString;
			if (string.IsNullOrEmpty(s) || !s.StartsWith("walkhop:", StringComparison.OrdinalIgnoreCase)) continue;
			DeepLink.Behandeln(s);
			behandelt = true;
		}
		return behandelt;
	}
}
