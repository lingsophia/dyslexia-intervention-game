using System;
using System.Collections.Generic;
using UnityEngine;

namespace AdaptiveIRT
{
    [Serializable]
    public sealed class CarnivalIrtExport
    {
        public int schema_version = 1;
        public string model_version;
        public string model_type;
        public float theta_prior = 0f;
        public float theta_min = -4f;
        public float theta_max = 4f;
        public float target_success_probability = 0.70f;
        public float[] acceptable_band;
        public PolicyThresholds policy_thresholds;
        public CarnivalTaskModel[] unity_tasks;
    }

    [Serializable]
    public sealed class PolicyThresholds
    {
        public int wrong_streak_scaffold = 2;
        public int correct_streak_challenge = 3;
        public int max_item_exposure = 3;
    }

    [Serializable]
    public sealed class CarnivalTaskModel
    {
        public string task_key;
        public string ability_group;
        public IrtItem[] items;
    }

    [Serializable]
    public sealed class IrtItem
    {
        public string item_id;
        public float beta;
        public int level;
        public string ability_group;
        public string domain;
        public int n_responses;
        public float correct_rate;
    }

    public sealed class IrtModel
    {
        private readonly CarnivalIrtExport export;
        private readonly Dictionary<string, CarnivalTaskModel> tasksByKey = new Dictionary<string, CarnivalTaskModel>();
        private readonly Dictionary<string, IrtItem> itemsByTaskAndId = new Dictionary<string, IrtItem>();

        public string ModelVersion { get { return export.model_version; } }
        public int SchemaVersion { get { return export.schema_version; } }
        public float ThetaPrior { get { return export.theta_prior; } }
        public float ThetaMin { get { return export.theta_min; } }
        public float ThetaMax { get { return export.theta_max; } }
        public float TargetSuccessProbability { get { return export.target_success_probability; } }
        public PolicyThresholds Thresholds { get { return export.policy_thresholds; } }

        private IrtModel(CarnivalIrtExport parsed)
        {
            export = parsed;
            if (export.policy_thresholds == null)
            {
                export.policy_thresholds = new PolicyThresholds();
            }
            if (export.unity_tasks == null)
            {
                export.unity_tasks = new CarnivalTaskModel[0];
            }

            foreach (CarnivalTaskModel task in export.unity_tasks)
            {
                if (task == null || string.IsNullOrEmpty(task.task_key))
                {
                    continue;
                }
                tasksByKey[task.task_key] = task;
                if (task.items == null)
                {
                    continue;
                }
                foreach (IrtItem item in task.items)
                {
                    if (item == null || string.IsNullOrEmpty(item.item_id))
                    {
                        continue;
                    }
                    itemsByTaskAndId[Key(task.task_key, item.item_id)] = item;
                }
            }
        }

        public static IrtModel FromJson(string json)
        {
            if (string.IsNullOrEmpty(json))
            {
                throw new ArgumentException("IRT model JSON is empty.");
            }
            CarnivalIrtExport parsed = JsonUtility.FromJson<CarnivalIrtExport>(json);
            if (parsed == null)
            {
                throw new ArgumentException("IRT model JSON could not be parsed.");
            }
            return new IrtModel(parsed);
        }

        public static IrtModel FromTextAsset(TextAsset asset)
        {
            if (asset == null)
            {
                throw new ArgumentNullException("asset");
            }
            return FromJson(asset.text);
        }

        public bool TryGetTask(string taskKey, out CarnivalTaskModel task)
        {
            return tasksByKey.TryGetValue(taskKey, out task);
        }

        public bool HasExactTaskScope(ICollection<string> expectedTaskKeys)
        {
            return expectedTaskKeys != null
                && tasksByKey.Count == expectedTaskKeys.Count
                && new HashSet<string>(tasksByKey.Keys).SetEquals(expectedTaskKeys);
        }

        public string GetAbilityGroup(string taskKey)
        {
            CarnivalTaskModel task;
            if (TryGetTask(taskKey, out task) && !string.IsNullOrEmpty(task.ability_group))
            {
                return task.ability_group;
            }
            return taskKey;
        }

        public bool TryGetItem(string taskKey, string itemId, out IrtItem item)
        {
            return itemsByTaskAndId.TryGetValue(Key(taskKey, itemId), out item);
        }

        public List<IrtItem> GetLegalLevelItems(string taskKey, int whichLevel, IList<string> currentLevelItemIds)
        {
            List<IrtItem> result = new List<IrtItem>();
            CarnivalTaskModel task;
            if (!TryGetTask(taskKey, out task) || task.items == null)
            {
                return result;
            }

            HashSet<string> legalIds = null;
            if (currentLevelItemIds != null && currentLevelItemIds.Count > 0)
            {
                legalIds = new HashSet<string>(currentLevelItemIds);
            }

            foreach (IrtItem item in task.items)
            {
                if (item.level != whichLevel)
                {
                    continue;
                }
                if (legalIds != null && !legalIds.Contains(item.item_id))
                {
                    continue;
                }
                result.Add(item);
            }
            return result;
        }

        public float ProbabilityCorrect(float theta, float beta)
        {
            return 1f / (1f + Mathf.Exp(-(theta - beta)));
        }

        private static string Key(string taskKey, string itemId)
        {
            return taskKey + "\n" + itemId;
        }
    }
}
