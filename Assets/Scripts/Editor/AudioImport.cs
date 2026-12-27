using UnityEditor;
using UnityEngine;

namespace GheeTown.EditorTools
{
    /// <summary>Songs and street noise stream from disk; the short engine loops stay in memory so they repeat without a gap.</summary>
    public class AudioImport : AssetPostprocessor
    {
        void OnPreprocessAudio()
        {
            if (!assetPath.Contains("Resources/Audio")) return; var a = (AudioImporter)assetImporter; bool loop = assetPath.EndsWith(".wav"); var s = a.defaultSampleSettings; s.loadType = loop ? AudioClipLoadType.DecompressOnLoad : AudioClipLoadType.Streaming; s.compressionFormat = loop ? AudioCompressionFormat.ADPCM : AudioCompressionFormat.Vorbis; s.quality = .6f; s.preloadAudioData = loop; a.defaultSampleSettings = s; a.forceToMono = loop;
        }
    }
}
