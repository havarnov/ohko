using System;
using Foundation;
using Ohko.Core;
using UIKit;

namespace Ohko.iOS;

[Register("AppDelegate")]
public class AppDelegate : UIApplicationDelegate
{
    public override UIWindow Window { get; set; }

     static void Main(string[] args)
     {
         UIApplication.Main(args, null, typeof(AppDelegate));
     }

    public override bool FinishedLaunching(UIApplication app, NSDictionary options)
    {
        Window = new UIWindow(UIScreen.MainScreen.Bounds);

        // Create and assign your GameViewController
        var gameController = new GameViewController();
        Window.RootViewController = gameController;

        Window.MakeKeyAndVisible();

        return true;
    }

    // (Optional) you can also enforce orientation here:
    public override UIInterfaceOrientationMask GetSupportedInterfaceOrientations(UIApplication application, UIWindow forWindow)
    {
        return UIInterfaceOrientationMask.Portrait;
    }
}

[Register("GameViewController")]
public class GameViewController : UIViewController
{
    private OhkoGame _game;

    public GameViewController(IntPtr handle) : base(handle)
    {
    }

    public GameViewController()
    {
    }

    public override void ViewDidLoad()
    {
        base.ViewDidLoad();

        // Start your MonoGame game
        _game = new OhkoGame(isFullScreen: true);

        // MonoGame already defers system gestures on all edges in full screen, but Reachability
        // (swipe down on the bottom edge) can't be disabled by apps. Tell the game how much of the
        // bottom is taken by the home indicator area so it can keep the control pad clear of it.
        var gameWindow = (UIWindow)_game.Services.GetService(typeof(UIWindow));
        _game.BottomSafeAreaFraction = () =>
            gameWindow.Bounds.Height > 0
                ? (float)(gameWindow.SafeAreaInsets.Bottom / gameWindow.Bounds.Height)
                : 0f;

        _game.Run();
    }

    // 👇 This is where you force portrait:
    public override UIInterfaceOrientationMask GetSupportedInterfaceOrientations()
    {
        // Only portrait
        return UIInterfaceOrientationMask.Portrait;
        // or: return UIInterfaceOrientationMask.Portrait | UIInterfaceOrientationMask.PortraitUpsideDown;
    }

    public override bool ShouldAutorotate()
    {
        // iOS can rotate, but only within the mask above
        return true;
    }
}