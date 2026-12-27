using System;
using System.Diagnostics;
using System.IO;
using UnityEngine;
using UnityEngine.Networking;
using Debug = UnityEngine.Debug;

namespace Populous.App.Original
{
    /// <summary>
    /// Clips of Ogg Vorbis files, decoded by Unity (which only reads them from a file). A long piece is streamed: decoded whole it
    /// stops the game for a third of a second and takes some 55 MB.
    /// </summary>
    internal static class OggClips
    {
        private const double GiveUpSeconds = 5;

        /// <summary>The clip of <paramref name="file"/>, or null, with a warning, when Unity cannot read it.</summary>
        /// <param name="file">The whole file.</param>
        /// <param name="name">The clip's name.</param>
        /// <param name="stream">Decode it while it plays. Such a clip can only play on one source at a time.</param>
        public static AudioClip Make(byte[] file, string name, bool stream)
        {
            string path = Path.Combine(Application.temporaryCachePath, "music-" + Guid.NewGuid().ToString("N") + ".ogg");
            try
            {
                File.WriteAllBytes(path, file);
                using (UnityWebRequest request = UnityWebRequestMultimedia.GetAudioClip(new Uri(path), AudioType.OGGVORBIS))
                {
                    var download = (DownloadHandlerAudioClip)request.downloadHandler;
                    download.streamAudio = stream;
                    request.SendWebRequest();
                    Stopwatch waited = Stopwatch.StartNew();
                    while (!request.isDone && waited.Elapsed.TotalSeconds < GiveUpSeconds)
                    {
                        System.Threading.Thread.Sleep(0); // a local file: some milliseconds
                    }

                    if (!request.isDone || request.result != UnityWebRequest.Result.Success)
                    {
                        Debug.LogWarning("[Audio] cannot read the music \"" + name + "\": " + (request.isDone ? request.error : "no answer"));
                        return null;
                    }

                    AudioClip clip = download.audioClip;
                    if (clip != null)
                    {
                        clip.name = name;
                        clip.hideFlags = HideFlags.DontSave;
                    }

                    return clip;
                }
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is InvalidOperationException)
            {
                Debug.LogWarning("[Audio] cannot read the music \"" + name + "\": " + e.Message);
                return null;
            }
            finally
            {
                Delete(path);
            }
        }

        private static void Delete(string path)
        {
            try
            {
                File.Delete(path);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                // The system empties that folder.
            }
        }
    }
}
