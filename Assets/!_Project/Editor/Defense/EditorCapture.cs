using System;
using System.Collections;
using System.IO;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CodingGame.Defense.Editor
{
    // The editor tools' two ways to take a picture, in one place:
    // Render: a camera drawn into a texture of the size asked for (no Game view needed).
    // Screen and SaveScreen: the Game view's own frame once it is drawn (ScreenCapture), in Play mode.
    public static class EditorCapture
    {
        // The camera's picture as PNG bytes, width x height, RGBA when `alpha` (a transparent background), RGB otherwise, with
        // `antiAliasing` samples. The camera's target and the active texture are put back.
        public static byte[] Render(Camera camera, int width, int height, bool alpha = false, int antiAliasing = 1)
        {
            var target = RenderTexture.GetTemporary(width, height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Default, antiAliasing);
            var image = new Texture2D(width, height, alpha ? TextureFormat.RGBA32 : TextureFormat.RGB24, false);
            var wasTarget = camera.targetTexture; var wasActive = RenderTexture.active;
            try
            {
                camera.targetTexture = target; camera.Render();
                RenderTexture.active = target;
                image.ReadPixels(new Rect(0, 0, width, height), 0, 0); image.Apply();
                return image.EncodeToPNG();
            }
            finally
            {
                camera.targetTexture = wasTarget; RenderTexture.active = wasActive;
                RenderTexture.ReleaseTemporary(target); Object.DestroyImmediate(image);
            }
        }

        // The Game view's frame as drawn, written to `path` as a PNG. Only after WaitForEndOfFrame.
        public static void SaveScreen(string path)
        {
            var image = ScreenCapture.CaptureScreenshotAsTexture();
            try { File.WriteAllBytes(path, image.EncodeToPNG()); }
            finally { Object.Destroy(image); }
        }
        // The Game view's next frame to `path`; `done` once it is written. In Play mode: the returned host waits for the frame
        // and is the caller's to destroy.
        public static GameObject Screen(string path, Action done)
        {
            var host = new GameObject("Screen capture").AddComponent<Shot>();
            host.path = path; host.done = done;
            return host.gameObject;
        }
        sealed class Shot : MonoBehaviour
        {
            public string path; public Action done;
            IEnumerator Start()
            {
                yield return new WaitForEndOfFrame();
                SaveScreen(path); done();
            }
        }
    }
}
