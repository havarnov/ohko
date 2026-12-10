using System;
using System.Runtime.Versioning;
using System.Threading.Tasks;
using MonoGame.Runtime.Browser.WebGL2;
using Ohko.Core;

namespace Ohko.Web;

[SupportedOSPlatform("browser")]
internal static class Program
{
    private static async Task Main()
    {
        // The page sizes the canvas (a portrait box, see wwwroot/index.html) and the back buffer follows it.
        try
        {
            await BrowserGame.RunAsync(new OhkoGame(isFullScreen: false));
        }
        catch (Exception exception)
        {
            // The page only shows a short message; log the full exception to the browser console.
            Console.Error.WriteLine(exception);
            throw;
        }
    }
}
