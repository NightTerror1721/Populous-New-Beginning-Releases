using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Populous.App.Saving
{
    /// <summary>
    /// The screenshot of a save (plan F17.3 L2): the frame the player sees, taken at the end of a frame with every
    /// screen-space overlay canvas (HUD, menus, console) hidden for that one frame, cropped to 16:9 and shrunk to
    /// <see cref="SaveSummaryPictures.ShotWidth"/> × <see cref="SaveSummaryPictures.ShotHeight"/> (JPG). A manual
    /// <c>Camera.Render</c> does not work here: the terrain, sky and water are drawn by passes that only run for the
    /// game view (the first try showed the trees alone).
    /// </summary>
    public static class SaveScreenshot
    {
        private const int JpgQuality = 80;

        /// <summary>
        /// Coroutine: hides the overlay canvases now, waits for the end of the frame, grabs it, shows them again and calls
        /// <paramref name="done"/> with the JPG (null when the grab failed).
        /// </summary>
        public static IEnumerator Capture(Action<byte[]> done)
        {
            List<Canvas> hidden = HideOverlays();
            yield return new WaitForEndOfFrame();
            byte[] jpg = null;
            try
            {
                jpg = Grab();
            }
            catch (Exception e) // any failure: the save goes on without a shot, and the caller's callback still runs
            {
                Debug.LogWarning("[Saves] no screenshot: " + e.Message);
            }
            finally
            {
                for (int i = 0; i < hidden.Count; i++)
                {
                    if (hidden[i] != null)
                    {
                        hidden[i].enabled = true;
                    }
                }
            }

            done?.Invoke(jpg);
        }

        // Every enabled root canvas drawn over the screen: the HUD's layers, the menus, the console.
        private static List<Canvas> HideOverlays()
        {
            var hidden = new List<Canvas>();
            Canvas[] canvases = UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < canvases.Length; i++)
            {
                Canvas c = canvases[i];
                if (c.enabled && c.isRootCanvas && c.renderMode == RenderMode.ScreenSpaceOverlay)
                {
                    c.enabled = false;
                    hidden.Add(c);
                }
            }

            return hidden;
        }

        // The pixels of the frame the 3D view covers: the viewport of the largest camera drawing to the screen (the whole
        // frame when there is none).
        private static Rect ViewRect(int width, int height)
        {
            Rect best = new Rect(0f, 0f, width, height);
            float area = -1f;
            Camera[] cameras = Camera.allCameras;
            for (int i = 0; i < cameras.Length; i++)
            {
                Camera c = cameras[i];
                if (c.targetTexture != null)
                {
                    continue;
                }

                Rect r = c.pixelRect;
                float a = r.width * r.height;
                if (a > area)
                {
                    area = a;
                    best = r;
                }
            }

            float x = Mathf.Clamp(best.x, 0f, width - 1f);
            float y = Mathf.Clamp(best.y, 0f, height - 1f);
            return new Rect(x, y, Mathf.Clamp(best.width, 1f, width - x), Mathf.Clamp(best.height, 1f, height - y));
        }

        private static byte[] Grab()
        {
            Texture2D frame = ScreenCapture.CaptureScreenshotAsTexture();
            if (frame == null)
            {
                return null;
            }

            int w = SaveSummaryPictures.ShotWidth, h = SaveSummaryPictures.ShotHeight;
            // The frame says that its colours are plain numbers, though they are those of the screen: they are copied as they are. A target
            // of the other kind would change them once more, and the picture would come out pale.
            RenderTextureReadWrite colours = frame.isDataSRGB ? RenderTextureReadWrite.sRGB : RenderTextureReadWrite.Linear;
            RenderTexture target = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32, colours);
            RenderTexture previous = RenderTexture.active;
            var shot = new Texture2D(w, h, TextureFormat.RGB24, false) { hideFlags = HideFlags.DontSave };
            try
            {
                // The middle 16:9 of the 3D view (the game camera's viewport: the HUD's column beside it is not cleared,
                // so the frame still holds the HUD there), an ultrawide view losing its sides, a 4:3 one its top and bottom.
                Rect view = ViewRect(frame.width, frame.height);
                float wanted = (float)w / h;
                float aspect = view.width / Mathf.Max(1f, view.height);
                float cropW = aspect > wanted ? view.height * wanted : view.width;
                float cropH = aspect > wanted ? view.height : view.width / wanted;
                Vector2 scale = new Vector2(cropW / frame.width, cropH / frame.height);
                Vector2 offset = new Vector2((view.x + ((view.width - cropW) * 0.5f)) / frame.width, (view.y + ((view.height - cropH) * 0.5f)) / frame.height);
                frame.filterMode = FilterMode.Bilinear;
                Graphics.Blit(frame, target, scale, offset);
                RenderTexture.active = target;
                shot.ReadPixels(new Rect(0, 0, w, h), 0, 0, false);
                shot.Apply(false, false);
                byte[] jpg = shot.EncodeToJPG(JpgQuality);
                return jpg != null && jpg.Length <= Populous.Data.Saving.SaveHeader.MaxImageBytes ? jpg : null;
            }
            finally
            {
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(target);
                UnityEngine.Object.Destroy(shot);
                UnityEngine.Object.Destroy(frame);
            }
        }
    }
}
