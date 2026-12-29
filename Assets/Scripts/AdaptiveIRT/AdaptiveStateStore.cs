using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;

namespace AdaptiveIRT
{
    [Serializable]
    public sealed class AdaptivePersistedState
    {
        public string userKey;
        public string modelVersion;
        public List<AdaptiveTaskState> tasks = new List<AdaptiveTaskState>();
    }

    [Serializable]
    public sealed class AdaptiveTaskState
    {
        public string taskKey;
        public string abilityGroup;
        public float theta;
        public float baselineTheta;
        public List<AdaptiveResponse> recentResponses = new List<AdaptiveResponse>();
        public List<ItemExposure> exposure = new List<ItemExposure>();
    }

    [Serializable]
    public sealed class ItemExposure
    {
        public string itemId;
        public int count;
    }

    public sealed class AdaptiveStateStore
    {
        private const string LegacyPrefKey = "AdaptiveIRT.State.v1";
        private const int MaxRecentResponses = 50;

        private readonly string modelVersion;
        private readonly string userKey;
        private readonly string path;
        private AdaptivePersistedState state;

        public AdaptiveStateStore(string modelVersion)
        {
            this.modelVersion = modelVersion;
            userKey = CurrentUserKey();
            path = Path.Combine(AdaptiveModelRepository.StorageDirectory, "state-" + Hash(userKey) + ".json");
            Load();
        }

        public float GetTheta(string abilityGroup, float defaultTheta)
        {
            return GetTask(abilityGroup, defaultTheta).theta;
        }

        public void SetTheta(string abilityGroup, float theta)
        {
            GetTask(abilityGroup, theta).theta = theta;
            Save();
        }

        public float GetBaselineTheta(string abilityGroup, float defaultTheta)
        {
            return GetTask(abilityGroup, defaultTheta).baselineTheta;
        }

        public List<AdaptiveResponse> GetRecentResponses(string abilityGroup)
        {
            return new List<AdaptiveResponse>(GetTask(abilityGroup, 0f).recentResponses);
        }

        public Dictionary<string, int> GetExposureMap(string abilityGroup)
        {
            Dictionary<string, int> map = new Dictionary<string, int>();
            foreach (ItemExposure item in GetTask(abilityGroup, 0f).exposure)
            {
                if (item != null && !string.IsNullOrEmpty(item.itemId))
                {
                    map[item.itemId] = item.count;
                }
            }
            return map;
        }

        public void AddResponse(string abilityGroup, AdaptiveResponse response)
        {
            AdaptiveTaskState task = GetTask(abilityGroup, 0f);
            response.abilityGroup = abilityGroup;
            task.recentResponses.Add(response);
            while (task.recentResponses.Count > MaxRecentResponses)
            {
                task.recentResponses.RemoveAt(0);
            }

            ItemExposure exposure = task.exposure.Find(x => x.itemId == response.itemId);
            if (exposure == null)
            {
                exposure = new ItemExposure { itemId = response.itemId, count = 0 };
                task.exposure.Add(exposure);
            }
            exposure.count++;
        }

        public static void ApplyServerTheta(
            string modelVersion,
            string abilityGroup,
            float theta,
            bool overwritePendingResponses = false)
        {
            AdaptiveStateStore store = new AdaptiveStateStore(modelVersion);
            AdaptiveTaskState task = store.GetTask(abilityGroup, theta);
            if (!overwritePendingResponses && task.recentResponses.Count > 0)
            {
                return;
            }
            task.theta = theta;
            task.baselineTheta = theta;
            task.recentResponses.Clear();
            store.Save();
        }

        public void Refresh()
        {
            Load();
        }

        private AdaptiveTaskState GetTask(string abilityGroup, float defaultTheta)
        {
            AdaptiveTaskState task = state.tasks.Find(x => x.abilityGroup == abilityGroup);
            if (task == null)
            {
                task = new AdaptiveTaskState
                {
                    taskKey = abilityGroup,
                    abilityGroup = abilityGroup,
                    theta = defaultTheta,
                    baselineTheta = defaultTheta,
                };
                state.tasks.Add(task);
            }
            return task;
        }

        private void Load()
        {
            try
            {
                if (File.Exists(path))
                {
                    state = JsonUtility.FromJson<AdaptivePersistedState>(File.ReadAllText(path));
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("[AdaptiveIRT] Ignoring unreadable local state: " + e.Message);
            }
            if (state == null || state.userKey != userKey || state.modelVersion != modelVersion)
            {
                state = new AdaptivePersistedState { userKey = userKey, modelVersion = modelVersion };
                Save();
            }
            if (state.tasks == null)
            {
                state.tasks = new List<AdaptiveTaskState>();
            }
            foreach (AdaptiveTaskState task in state.tasks)
            {
                if (task.recentResponses == null)
                {
                    task.recentResponses = new List<AdaptiveResponse>();
                }
                if (task.exposure == null)
                {
                    task.exposure = new List<ItemExposure>();
                }
            }
            if (PlayerPrefs.HasKey(LegacyPrefKey))
            {
                PlayerPrefs.DeleteKey(LegacyPrefKey);
                PlayerPrefs.Save();
            }
        }

        private void Save()
        {
            state.userKey = userKey;
            state.modelVersion = modelVersion;
            Directory.CreateDirectory(AdaptiveModelRepository.StorageDirectory);
            string temp = path + ".tmp";
            File.WriteAllText(temp, JsonUtility.ToJson(state));
            if (File.Exists(path))
            {
                File.Replace(temp, path, null);
            }
            else
            {
                File.Move(temp, path);
            }
        }

        public static string CurrentUserKey()
        {
            if (!string.IsNullOrEmpty(Utils.username))
            {
                return "user:" + Utils.username;
            }
            return "guest:" + SystemInfo.deviceUniqueIdentifier;
        }

        private static string Hash(string value)
        {
            using (SHA256 sha = SHA256.Create())
            {
                byte[] bytes = sha.ComputeHash(Encoding.UTF8.GetBytes(value ?? string.Empty));
                StringBuilder result = new StringBuilder();
                for (int i = 0; i < 12; i++)
                {
                    result.Append(bytes[i].ToString("x2"));
                }
                return result.ToString();
            }
        }
    }
}
