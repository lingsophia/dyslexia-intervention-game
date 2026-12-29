using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;

namespace AdaptiveIRT
{
    public static class AdaptiveModelRepository
    {
        private const string BundledResourcePath = "AdaptiveIRT/carnival_irt_20260730";
        private const string CachedFileName = "current-model.json";
        private static readonly string[] AdaptiveTaskKeys =
        {
            "MA_Char", "MA_SX", "OPC_1_Drop", "OPC_2_Pick", "OR_Radical",
            "OR_Sub", "PA_Onset", "PA_Rhyme", "PA_Tone", "Pitch_Dis",
            "Pitch_Match", "Rhythm_Dis", "Rhythm_Rep", "SX_Order", "Visual_Click",
        };
        private static IrtModel cachedModel;

        public static string StorageDirectory
        {
            get { return Path.Combine(Application.persistentDataPath, "AdaptiveIRT"); }
        }

        public static string CachedModelPath
        {
            get { return Path.Combine(StorageDirectory, CachedFileName); }
        }

        public static IrtModel LoadBestAvailable()
        {
            if (cachedModel != null)
            {
                return cachedModel;
            }
            try
            {
                if (File.Exists(CachedModelPath))
                {
                    cachedModel = Validate(File.ReadAllText(CachedModelPath));
                    return cachedModel;
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("[AdaptiveIRT] Cached model rejected: " + e.Message);
            }

            TextAsset bundled = Resources.Load<TextAsset>(BundledResourcePath);
            if (bundled == null)
            {
                return null;
            }
            cachedModel = Validate(bundled.text);
            return cachedModel;
        }

        public static bool Install(string json, string expectedSha256, out string error)
        {
            error = string.Empty;
            try
            {
                if (!string.Equals(Sha256(json), expectedSha256, StringComparison.OrdinalIgnoreCase))
                {
                    throw new InvalidDataException("Downloaded model checksum does not match the manifest.");
                }
                IrtModel parsed = Validate(json);
                Directory.CreateDirectory(StorageDirectory);
                string temp = CachedModelPath + ".tmp";
                File.WriteAllText(temp, json, new UTF8Encoding(false));
                if (File.Exists(CachedModelPath))
                {
                    File.Replace(temp, CachedModelPath, null);
                }
                else
                {
                    File.Move(temp, CachedModelPath);
                }
                cachedModel = parsed;
                return true;
            }
            catch (Exception e)
            {
                error = e.Message;
                return false;
            }
        }

        private static IrtModel Validate(string json)
        {
            IrtModel model = IrtModel.FromJson(json);
            if (model.SchemaVersion != 2 || string.IsNullOrEmpty(model.ModelVersion)
                || !model.HasExactTaskScope(AdaptiveTaskKeys))
            {
                throw new InvalidDataException("Unsupported adaptive model schema or task scope.");
            }
            return model;
        }

        private static string Sha256(string text)
        {
            using (SHA256 sha = SHA256.Create())
            {
                byte[] bytes = sha.ComputeHash(Encoding.UTF8.GetBytes(text));
                StringBuilder result = new StringBuilder();
                foreach (byte value in bytes)
                {
                    result.Append(value.ToString("x2"));
                }
                return result.ToString();
            }
        }
    }
}
