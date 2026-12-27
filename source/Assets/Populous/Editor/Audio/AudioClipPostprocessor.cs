using UnityEditor;
using UnityEngine;

namespace Populous.Editor.Audio
{
    /// <summary>
    /// Import settings of the audio art (plan F14.1, D12): short samples are kept lossless and decompressed on load (mono,
    /// their own rate); music (<c>…/music/</c>) streams as Vorbis. Set here so the 500+ clips need no per-file setup.
    /// </summary>
    internal sealed class AudioClipPostprocessor : AssetPostprocessor
    {
        private void OnPreprocessAudio()
        {
            if (!assetPath.StartsWith(OriginalAudioImporter.ArtFolder + "/", System.StringComparison.Ordinal))
            {
                return;
            }

            UnityEditor.AudioImporter importer = (UnityEditor.AudioImporter)assetImporter;
            bool music = assetPath.Contains("/music/");
            importer.forceToMono = !music;
            importer.loadInBackground = music;
            importer.ambisonic = false;
            AudioImporterSampleSettings settings = importer.defaultSampleSettings;
            settings.loadType = music ? AudioClipLoadType.Streaming : AudioClipLoadType.DecompressOnLoad;
            settings.compressionFormat = music ? AudioCompressionFormat.Vorbis : AudioCompressionFormat.PCM;
            settings.quality = 1f;
            settings.sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate;
            settings.preloadAudioData = !music;
            importer.defaultSampleSettings = settings;
        }
    }
}
