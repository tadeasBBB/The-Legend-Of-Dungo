using UnityEngine;

// This file came with Unity's 2D project template; it is not part of your game.
// A namespace groups code so names do not clash.
namespace Unity.U2D.Welcome
{
    // Lets you create this asset from the "Create" menu in the Editor.
    [CreateAssetMenu(fileName = "Welcome2DScript", menuName = "Welcome/Welcome2DScript")]
    class Welcome2DScript : ScriptableObject
    {
        // Opens Unity's web page about 2D in the browser.
        public static void Open2DLandingPage()
        {
            Application.OpenURL("https://unity.com/features/2d");
        }
    }
}
