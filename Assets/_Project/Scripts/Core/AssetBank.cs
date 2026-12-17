using System;
using System.Collections.Generic;
using UnityEngine;

namespace Mahjong.Core
{
    /// <summary>
    /// All artwork and audio ship inside the repository as base64 text
    /// under Resources/ArtB64 and Resources/AudioB64. The GitHub push
    /// route for this project is text only, and base64 keeps every PNG
    /// and WAV byte exact while staying pushable. Assets are decoded
    /// once during the loading screen and cached here.
    /// </summary>
    public static class AssetBank
    {
        private static readonly Dictionary<string, Sprite> Sprites = new Dictionary<string, Sprite>();
        private static readonly Dictionary<string, AudioClip> Clips = new Dictionary<string, AudioClip>();

        public static readonly string[] TileNames = BuildTileNames();

        public static readonly string[] ArtNames =
        {
            "bg_menu", "bg_game",
            "icon_hint", "icon_undo", "icon_shuffle", "icon_pause", "icon_play",
            "icon_star", "icon_star_empty", "icon_lock", "icon_sound_on",
            "icon_sound_off", "icon_back", "icon_home", "icon_restart",
            "icon_levels", "icon_trophy", "petal", "spark"
        };

        public static readonly string[] AudioNames =
        {
            "click", "select", "match", "error", "shuffle", "deal",
            "win", "lose", "button", "music"
        };

        private static string[] BuildTileNames()
        {
            var names = new string[42];
            for (int i = 0; i < names.Length; i++) names[i] = "tile_" + i.ToString("00");
            return names;
        }

        public static int TotalCount
        {
            get { return TileNames.Length + ArtNames.Length + AudioNames.Length; }
        }

        /// <summary>Decode everything, reporting 0..1 progress per asset.</summary>
        public static IEnumerable<float> LoadAll()
        {
            int done = 0;
            foreach (string name in TileNames)
            {
                LoadSprite(name);
                done++;
                yield return done / (float)TotalCount;
            }
            foreach (string name in ArtNames)
            {
                LoadSprite(name);
                done++;
                yield return done / (float)TotalCount;
            }
            foreach (string name in AudioNames)
            {
                LoadClip(name);
                done++;
                yield return done / (float)TotalCount;
            }
        }

        public static Sprite Sprite(string name)
        {
            Sprite sprite;
            if (Sprites.TryGetValue(name, out sprite)) return sprite;
            return LoadSprite(name);
        }

        public static Sprite TileSprite(int type)
        {
            return Sprite(TileNames[Mathf.Clamp(type, 0, TileNames.Length - 1)]);
        }

        public static AudioClip Clip(string name)
        {
            AudioClip clip;
            if (Clips.TryGetValue(name, out clip)) return clip;
            return LoadClip(name);
        }

        private static byte[] ReadBytes(string folder, string name)
        {
            TextAsset asset = Resources.Load<TextAsset>(folder + "/" + name);
            if (asset == null)
            {
                Debug.LogError("Mahjong: missing embedded asset " + folder + "/" + name);
                return null;
            }
            try
            {
                return Convert.FromBase64String(asset.text.Trim());
            }
            catch (FormatException e)
            {
                Debug.LogError("Mahjong: bad base64 in " + name + ": " + e.Message);
                return null;
            }
        }

        private static Sprite LoadSprite(string name)
        {
            byte[] bytes = ReadBytes("ArtB64", name);
            if (bytes == null) return null;
            var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            texture.filterMode = FilterMode.Bilinear;
            texture.wrapMode = TextureWrapMode.Clamp;
            if (!texture.LoadImage(bytes))
            {
                Debug.LogError("Mahjong: could not decode PNG " + name);
                return null;
            }
            texture.name = name;
            var sprite = UnityEngine.Sprite.Create(
                texture,
                new Rect(0f, 0f, texture.width, texture.height),
                new Vector2(0.5f, 0.5f),
                100f);
            sprite.name = name;
            Sprites[name] = sprite;
            return sprite;
        }

        private static AudioClip LoadClip(string name)
        {
            byte[] bytes = ReadBytes("AudioB64", name);
            if (bytes == null) return null;
            AudioClip clip = DecodeWav(name, bytes);
            if (clip != null) Clips[name] = clip;
            return clip;
        }

        /// <summary>Minimal RIFF/WAV reader: 16 bit PCM, any channel count.</summary>
        private static AudioClip DecodeWav(string name, byte[] bytes)
        {
            if (bytes.Length < 44) return null;
            int channels = BitConverter.ToInt16(bytes, 22);
            int sampleRate = BitConverter.ToInt32(bytes, 24);
            int bitsPerSample = BitConverter.ToInt16(bytes, 34);

            int dataOffset = -1;
            int dataLength = 0;
            int pos = 12;
            while (pos + 8 <= bytes.Length)
            {
                string chunkId = System.Text.Encoding.ASCII.GetString(bytes, pos, 4);
                int chunkSize = BitConverter.ToInt32(bytes, pos + 4);
                if (chunkId == "data")
                {
                    dataOffset = pos + 8;
                    dataLength = Mathf.Min(chunkSize, bytes.Length - dataOffset);
                    break;
                }
                pos += 8 + chunkSize + (chunkSize % 2);
            }
            if (dataOffset < 0 || channels <= 0 || sampleRate <= 0 || bitsPerSample != 16)
            {
                Debug.LogError("Mahjong: unsupported WAV " + name);
                return null;
            }

            int frames = dataLength / (2 * channels);
            var samples = new float[frames * channels];
            for (int i = 0; i < samples.Length; i++)
            {
                short value = BitConverter.ToInt16(bytes, dataOffset + i * 2);
                samples[i] = value / 32768f;
            }
            AudioClip clip = AudioClip.Create(name, frames, channels, sampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }
    }
}
