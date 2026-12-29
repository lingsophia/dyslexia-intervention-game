using System;
using System.Collections.Generic;
using UnityEngine;
using Newtonsoft.Json.Linq;

namespace AdaptiveIRT
{
    public sealed class AdaptiveIrtRuntimeBridge
    {
        private readonly string taskKey;
        private readonly string abilityGroup;
        private readonly string sessionId = Guid.NewGuid().ToString("N");
        private readonly LevelBehaviour resultOwner;
        private readonly IrtModel model;
        private readonly AdaptiveStateStore store;
        private readonly ThetaEstimator thetaEstimator;
        private readonly WithinLevelPolicy policy;
        private readonly List<AdaptiveResponse> sessionResponses = new List<AdaptiveResponse>();
        private float theta;
        private int currentLevel = -1;
        private int nextSequenceIndex;
        private int openSequenceIndex = -1;
        private string openItemId = string.Empty;
        private bool openFirstCorrect;
        private int openAttemptCount;
        private bool openScaffolded;
        private string openOccurredAt = string.Empty;

        public bool Enabled { get; private set; }
        public AdaptiveItemDecision LastDecision { get; private set; }
        public string ModelVersion { get { return model != null ? model.ModelVersion : string.Empty; } }
        public float CurrentTheta { get { return theta; } }

        private AdaptiveIrtRuntimeBridge(string taskKey, IrtModel model, LevelBehaviour resultOwner)
        {
            this.taskKey = taskKey;
            this.model = model;
            this.resultOwner = resultOwner;
            abilityGroup = model.GetAbilityGroup(taskKey);
            store = new AdaptiveStateStore(model.ModelVersion);
            thetaEstimator = new ThetaEstimator(model);
            policy = new WithinLevelPolicy(model);
            theta = store.GetTheta(abilityGroup, model.ThetaPrior);
            Enabled = true;
            if (resultOwner != null)
            {
                resultOwner.InitAdaptiveSession(sessionId, model.ModelVersion);
            }
        }

        public static AdaptiveIrtRuntimeBridge Create(string taskKey, string logOwner, LevelBehaviour resultOwner)
        {
            IrtModel parsed = AdaptiveModelRepository.LoadBestAvailable();
            if (parsed == null)
            {
                Debug.LogWarning($"[AdaptiveIRT][{logOwner}] No validated model is available. Using original order.");
                return null;
            }

            try
            {
                CarnivalTaskModel task;
                if (!parsed.TryGetTask(taskKey, out task))
                {
                    Debug.LogWarning($"[AdaptiveIRT][{logOwner}] Task {taskKey} not found in model {parsed.ModelVersion}. Using original order.");
                    return null;
                }

                AdaptiveIrtRuntimeBridge bridge = new AdaptiveIrtRuntimeBridge(taskKey, parsed, resultOwner);
                Debug.Log($"[AdaptiveIRT][{logOwner}] Loaded model={parsed.ModelVersion}, task={taskKey}, theta={bridge.theta:0.000}");
                return bridge;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[AdaptiveIRT][{logOwner}] Init failed. Using original order. {e}");
                return null;
            }
        }

        public AdaptiveItemDecision ApplyToRows(
            string sceneName,
            int whichLevel,
            int currentSlot,
            int questionTotal,
            string[][] rows,
            Func<string[], string> itemIdForRow,
            string logOwner)
        {
            LastDecision = null;
            try
            {
                if (!Enabled || rows == null || itemIdForRow == null || currentSlot < 0 || currentSlot >= rows.Length)
                {
                    return null;
                }
                currentLevel = whichLevel;

                List<string> remainingIds = new List<string>();
                for (int i = currentSlot; i < rows.Length; i++)
                {
                    string itemId = SafeItemId(itemIdForRow, rows[i]);
                    if (!string.IsNullOrEmpty(itemId))
                    {
                        remainingIds.Add(itemId);
                    }
                }

                AdaptiveItemDecision decision = policy.ChooseNextItem(
                    sceneName,
                    whichLevel,
                    taskKey,
                    remainingIds,
                    theta,
                    GetSessionResponsesForLevel(whichLevel),
                    store.GetExposureMap(abilityGroup)
                );
                if (decision == null || string.IsNullOrEmpty(decision.itemId))
                {
                    return null;
                }

                int selectedIndex = FindRowIndex(rows, currentSlot, decision.itemId, itemIdForRow);
                if (selectedIndex < 0)
                {
                    Debug.LogWarning($"[AdaptiveIRT][{logOwner}] Selected item not found in remaining rows: {decision.itemId}");
                    return null;
                }

                if (selectedIndex != currentSlot)
                {
                    string[] tmp = rows[currentSlot];
                    rows[currentSlot] = rows[selectedIndex];
                    rows[selectedIndex] = tmp;
                }

                LastDecision = decision;
                Debug.Log($"[AdaptiveIRT][{logOwner}] task={taskKey}, level={whichLevel}, slot={currentSlot + 1}/{questionTotal}, theta={theta:0.000}, selected={decision.itemId}, scaffold={decision.scaffold}, reason={decision.reason}, p={decision.predictedSuccess:0.000}");
                return decision;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[AdaptiveIRT][{logOwner}] ApplyToRows failed, using original order. {e}");
                return null;
            }
        }

        public AdaptiveItemDecision ApplyToRowsWithParallel(
            string sceneName,
            int whichLevel,
            int currentSlot,
            int questionTotal,
            string[][] rows,
            string[][] parallelRows,
            Func<string[], string> itemIdForRow,
            string logOwner)
        {
            LastDecision = null;
            try
            {
                if (!Enabled || rows == null || parallelRows == null || itemIdForRow == null || currentSlot < 0 || currentSlot >= rows.Length)
                {
                    return null;
                }
                currentLevel = whichLevel;

                List<string> remainingIds = new List<string>();
                for (int i = currentSlot; i < rows.Length; i++)
                {
                    string itemId = SafeItemId(itemIdForRow, rows[i]);
                    if (!string.IsNullOrEmpty(itemId))
                    {
                        remainingIds.Add(itemId);
                    }
                }

                AdaptiveItemDecision decision = policy.ChooseNextItem(
                    sceneName,
                    whichLevel,
                    taskKey,
                    remainingIds,
                    theta,
                    GetSessionResponsesForLevel(whichLevel),
                    store.GetExposureMap(abilityGroup)
                );
                if (decision == null || string.IsNullOrEmpty(decision.itemId))
                {
                    return null;
                }

                int selectedIndex = FindRowIndex(rows, currentSlot, decision.itemId, itemIdForRow);
                if (selectedIndex < 0)
                {
                    Debug.LogWarning($"[AdaptiveIRT][{logOwner}] Selected item not found in remaining rows: {decision.itemId}");
                    return null;
                }

                if (selectedIndex != currentSlot)
                {
                    string[] tmp = rows[currentSlot];
                    rows[currentSlot] = rows[selectedIndex];
                    rows[selectedIndex] = tmp;

                    if (currentSlot < parallelRows.Length && selectedIndex < parallelRows.Length)
                    {
                        string[] parallelTmp = parallelRows[currentSlot];
                        parallelRows[currentSlot] = parallelRows[selectedIndex];
                        parallelRows[selectedIndex] = parallelTmp;
                    }
                }

                LastDecision = decision;
                Debug.Log($"[AdaptiveIRT][{logOwner}] task={taskKey}, level={whichLevel}, slot={currentSlot + 1}/{questionTotal}, theta={theta:0.000}, selected={decision.itemId}, scaffold={decision.scaffold}, reason={decision.reason}, p={decision.predictedSuccess:0.000}");
                return decision;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[AdaptiveIRT][{logOwner}] ApplyToRowsWithParallel failed, using original order. {e}");
                return null;
            }
        }
        public AdaptiveItemDecision ApplyToRowGroups(
            string sceneName,
            int whichLevel,
            int currentSlot,
            int questionTotal,
            string[][][] rows,
            Func<string[][], string> itemIdForRowGroup,
            string logOwner)
        {
            LastDecision = null;
            try
            {
                if (!Enabled || rows == null || itemIdForRowGroup == null || currentSlot < 0 || currentSlot >= rows.Length)
                {
                    return null;
                }
                currentLevel = whichLevel;

                List<string> remainingIds = new List<string>();
                for (int i = currentSlot; i < rows.Length; i++)
                {
                    string itemId = SafeGroupItemId(itemIdForRowGroup, rows[i]);
                    if (!string.IsNullOrEmpty(itemId))
                    {
                        remainingIds.Add(itemId);
                    }
                }

                AdaptiveItemDecision decision = policy.ChooseNextItem(
                    sceneName,
                    whichLevel,
                    taskKey,
                    remainingIds,
                    theta,
                    GetSessionResponsesForLevel(whichLevel),
                    store.GetExposureMap(abilityGroup)
                );
                if (decision == null || string.IsNullOrEmpty(decision.itemId))
                {
                    return null;
                }

                int selectedIndex = FindRowGroupIndex(rows, currentSlot, decision.itemId, itemIdForRowGroup);
                if (selectedIndex < 0)
                {
                    Debug.LogWarning($"[AdaptiveIRT][{logOwner}] Selected grouped item not found in remaining rows: {decision.itemId}");
                    return null;
                }

                if (selectedIndex != currentSlot)
                {
                    string[][] tmp = rows[currentSlot];
                    rows[currentSlot] = rows[selectedIndex];
                    rows[selectedIndex] = tmp;
                }

                LastDecision = decision;
                Debug.Log($"[AdaptiveIRT][{logOwner}] task={taskKey}, level={whichLevel}, slot={currentSlot + 1}/{questionTotal}, theta={theta:0.000}, selected={decision.itemId}, scaffold={decision.scaffold}, reason={decision.reason}, p={decision.predictedSuccess:0.000}");
                return decision;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[AdaptiveIRT][{logOwner}] ApplyToRowGroups failed, using original order. {e}");
                return null;
            }
        }
        public AdaptiveItemDecision ApplyToJArrayRows(
            string sceneName,
            int whichLevel,
            int currentSlot,
            int questionTotal,
            JArray rows,
            Func<JToken, string> itemIdForRow,
            string logOwner)
        {
            LastDecision = null;
            try
            {
                if (!Enabled || rows == null || itemIdForRow == null || currentSlot < 0 || currentSlot >= rows.Count)
                {
                    return null;
                }
                currentLevel = whichLevel;

                List<string> remainingIds = new List<string>();
                for (int i = currentSlot; i < rows.Count; i++)
                {
                    string itemId = SafeJTokenItemId(itemIdForRow, rows[i]);
                    if (!string.IsNullOrEmpty(itemId))
                    {
                        remainingIds.Add(itemId);
                    }
                }

                AdaptiveItemDecision decision = policy.ChooseNextItem(
                    sceneName,
                    whichLevel,
                    taskKey,
                    remainingIds,
                    theta,
                    GetSessionResponsesForLevel(whichLevel),
                    store.GetExposureMap(abilityGroup)
                );
                if (decision == null || string.IsNullOrEmpty(decision.itemId))
                {
                    return null;
                }

                int selectedIndex = FindJArrayRowIndex(rows, currentSlot, decision.itemId, itemIdForRow);
                if (selectedIndex < 0)
                {
                    Debug.LogWarning($"[AdaptiveIRT][{logOwner}] Selected JArray item not found in remaining rows: {decision.itemId}");
                    return null;
                }

                if (selectedIndex != currentSlot)
                {
                    JToken tmp = rows[currentSlot].DeepClone();
                    rows[currentSlot] = rows[selectedIndex].DeepClone();
                    rows[selectedIndex] = tmp;
                }

                LastDecision = decision;
                Debug.Log($"[AdaptiveIRT][{logOwner}] task={taskKey}, level={whichLevel}, slot={currentSlot + 1}/{questionTotal}, theta={theta:0.000}, selected={decision.itemId}, scaffold={decision.scaffold}, reason={decision.reason}, p={decision.predictedSuccess:0.000}");
                return decision;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[AdaptiveIRT][{logOwner}] ApplyToJArrayRows failed, using original order. {e}");
                return null;
            }
        }

        public void RecordResponse(string itemId, int statusValue, float responseSeconds, string logOwner)
        {
            RecordAttemptInternal(itemId, statusValue, responseSeconds, true, 1, true, logOwner);
        }

        public void RecordAttempt(
            string itemId,
            int statusValue,
            float responseSeconds,
            bool firstAttempt,
            int attemptNumber,
            string logOwner)
        {
            RecordAttemptInternal(
                itemId,
                statusValue,
                responseSeconds,
                firstAttempt,
                attemptNumber,
                statusValue == 1,
                logOwner);
        }

        private void RecordAttemptInternal(
            string itemId,
            int statusValue,
            float responseSeconds,
            bool firstAttempt,
            int attemptNumber,
            bool questionCompleted,
            string logOwner)
        {
            if (!Enabled || string.IsNullOrEmpty(itemId))
            {
                return;
            }

            try
            {
                AdaptiveResponse response = new AdaptiveResponse
                {
                    taskKey = taskKey,
                    abilityGroup = abilityGroup,
                    itemId = itemId,
                    level = currentLevel,
                    correct = statusValue == 1 ? 1 : 0,
                    scaffolded = LastDecision != null && LastDecision.scaffold,
                    responseTime = responseSeconds,
                    unixTimeSeconds = (long)(DateTime.UtcNow - new DateTime(1970, 1, 1)).TotalSeconds,
                };
                string now = DateTime.UtcNow.ToString("o");
                if (firstAttempt || openSequenceIndex < 0 || openItemId != itemId)
                {
                    openSequenceIndex = nextSequenceIndex++;
                    openItemId = itemId;
                    openFirstCorrect = response.correct == 1;
                    openAttemptCount = 1;
                    openScaffolded = response.scaffolded;
                    openOccurredAt = now;
                }
                else
                {
                    openAttemptCount = Math.Max(openAttemptCount + 1, attemptNumber);
                }
                if (resultOwner != null)
                {
                    resultOwner.SaveAdaptiveQuestionResponse(
                        openSequenceIndex,
                        new JObject
                        {
                            ["sequenceIndex"] = openSequenceIndex,
                            ["itemId"] = openItemId,
                            ["firstAttemptCorrect"] = openFirstCorrect,
                            ["attemptCount"] = openAttemptCount,
                            ["eventualCorrect"] = response.correct == 1,
                            ["scaffolded"] = openScaffolded,
                            ["answeredAt"] = openOccurredAt,
                        });
                }
                if (firstAttempt)
                {
                    store.Refresh();
                    theta = store.GetTheta(abilityGroup, model.ThetaPrior);
                    sessionResponses.Add(response);
                    store.AddResponse(abilityGroup, response);
                    theta = thetaEstimator.EstimateTheta(
                        taskKey,
                        store.GetRecentResponses(abilityGroup),
                        store.GetBaselineTheta(abilityGroup, model.ThetaPrior));
                    store.SetTheta(abilityGroup, theta);
                }
                if (questionCompleted)
                {
                    openSequenceIndex = -1;
                    openItemId = string.Empty;
                }
                Debug.Log($"[AdaptiveIRT][{logOwner}] response item={response.itemId}, correct={response.correct}, theta={theta:0.000}, responseTime={response.responseTime:0.000}s");
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[AdaptiveIRT][{logOwner}] Failed to record response for item={itemId}. {e}");
            }
        }

        private List<AdaptiveResponse> GetSessionResponsesForLevel(int whichLevel)
        {
            return sessionResponses.FindAll(response => response != null && response.level == whichLevel);
        }

        private static int FindRowIndex(string[][] rows, int startIndex, string itemId, Func<string[], string> itemIdForRow)
        {
            for (int i = startIndex; i < rows.Length; i++)
            {
                if (SafeItemId(itemIdForRow, rows[i]) == itemId)
                {
                    return i;
                }
            }
            return -1;
        }

        private static int FindRowGroupIndex(string[][][] rows, int startIndex, string itemId, Func<string[][], string> itemIdForRowGroup)
        {
            for (int i = startIndex; i < rows.Length; i++)
            {
                if (SafeGroupItemId(itemIdForRowGroup, rows[i]) == itemId)
                {
                    return i;
                }
            }
            return -1;
        }
        private static int FindJArrayRowIndex(JArray rows, int startIndex, string itemId, Func<JToken, string> itemIdForRow)
        {
            for (int i = startIndex; i < rows.Count; i++)
            {
                if (SafeJTokenItemId(itemIdForRow, rows[i]) == itemId)
                {
                    return i;
                }
            }
            return -1;
        }

        private static string SafeJTokenItemId(Func<JToken, string> itemIdForRow, JToken row)
        {
            if (row == null)
            {
                return string.Empty;
            }
            try
            {
                return itemIdForRow(row) ?? string.Empty;
            }
            catch
            {
                return string.Empty;
            }
        }

        private static string SafeItemId(Func<string[], string> itemIdForRow, string[] row)
        {
            if (row == null)
            {
                return string.Empty;
            }
            try
            {
                return itemIdForRow(row) ?? string.Empty;
            }
            catch
            {
                return string.Empty;
            }
        }

        private static string SafeGroupItemId(Func<string[][], string> itemIdForRowGroup, string[][] row)
        {
            if (row == null)
            {
                return string.Empty;
            }
            try
            {
                return itemIdForRowGroup(row) ?? string.Empty;
            }
            catch
            {
                return string.Empty;
            }
        }
    }
}
