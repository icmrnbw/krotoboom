using System.IO;
using UnityEditor;
using UnityEngine;

namespace Krotoboom.EditorTools
{
    /// <summary>
    /// Import settings for the generated pictures (Tools/art): plain textures with mipmaps, cut up at
    /// run time with atlas.json. Setting them here keeps the .meta files small and the same everywhere.
    /// Unity packs a picture with mipmaps only if its sides are powers of two (build.py sees to that);
    /// the panels of the campaign have other sides and no mipmaps.
    /// </summary>
    sealed class ComicImporter : AssetPostprocessor
    {
        const string Dir = "Assets/Resources/Comic/";

        public override uint GetVersion() => 6;

        /// <summary>Music stays packed in memory (a minute and a half would take 16 MB unpacked), effects are ready to play at once.</summary>
        void OnPreprocessAudio()
        {
            if (!assetPath.StartsWith("Assets/Resources/Audio/")) return;
            var a = (AudioImporter)assetImporter;
            bool music = assetPath.Contains("/Music/"), loop = assetPath.Contains("_loop");
            var s = a.defaultSampleSettings;
            s.loadType = music ? AudioClipLoadType.CompressedInMemory : AudioClipLoadType.DecompressOnLoad;
            s.compressionFormat = AudioCompressionFormat.Vorbis;
            s.quality = music ? .55f : loop ? .5f : .7f;
            s.sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate;
            s.preloadAudioData = true;
            a.defaultSampleSettings = s;
            a.forceToMono = false; a.loadInBackground = music;
        }

        void OnPreprocessTexture()
        {
            var t = (TextureImporter)assetImporter;
            if (assetPath.StartsWith("Assets/Icon/"))
            {
                t.textureType = TextureImporterType.Default; t.mipmapEnabled = false; t.npotScale = TextureImporterNPOTScale.None; t.alphaIsTransparency = true;
                t.maxTextureSize = 4096; t.textureCompression = TextureImporterCompression.Uncompressed;
            }
            if (!assetPath.StartsWith(Dir)) return;
            string n = Path.GetFileNameWithoutExtension(assetPath);
            bool sheet = n.StartsWith("sheet_"), data = n == "marks";
            bool panel = assetPath.EndsWith(".jpg"), tiles = sheet || data || n == "specks", band = n.StartsWith("city") || n.StartsWith("front") || n.StartsWith("water");
            t.textureType = TextureImporterType.Default;
            t.textureShape = TextureImporterShape.Texture2D;
            t.sRGBTexture = !data;
            t.alphaSource = TextureImporterAlphaSource.FromInput;
            t.alphaIsTransparency = !sheet && !data;
            t.isReadable = false;
            t.mipmapEnabled = !panel;
            t.npotScale = TextureImporterNPOTScale.None;
            t.filterMode = tiles ? FilterMode.Trilinear : FilterMode.Bilinear;
            t.wrapModeU = tiles || band ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
            t.wrapModeV = tiles ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
            t.maxTextureSize = 4096;
            t.textureCompression = TextureImporterCompression.Uncompressed;
            t.SetPlatformTextureSettings(new TextureImporterPlatformSettings
            {
                name = "Android", overridden = true, maxTextureSize = 4096, compressionQuality = 60,
                format = n is "ui" or "cast" or "title" || data ? TextureImporterFormat.ASTC_4x4 : n is "fx" or "world" or "words" ? TextureImporterFormat.ASTC_5x5 : TextureImporterFormat.ASTC_6x6,
            });
        }
    }
}
