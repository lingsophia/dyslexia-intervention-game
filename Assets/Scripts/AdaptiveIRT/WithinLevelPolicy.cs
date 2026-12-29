using System;
using System.Collections.Generic;
using UnityEngine;

namespace AdaptiveIRT
{
    public sealed class AdaptiveItemDecision
    {
        public string itemId;
        public bool scaffold;
        public string reason;
        public float predictedSuccess;
    }

    public sealed class WithinLevelPolicy
    {
        private readonly IrtModel model;

        public WithinLevelPolicy(IrtModel model)
        {
            this.model = model;
        }

        public AdaptiveItemDecision ChooseNextItem(
            string sceneName,
            int whichLevel,
            string taskKey,
            IList<string> currentLevelItemIds,
            float theta,
            IList<AdaptiveResponse> recentResponses,
            IDictionary<string, int> exposureByItem)
        {
            List<IrtItem> legalItems = model.GetLegalLevelItems(taskKey, whichLevel, currentLevelItemIds);
            if (legalItems.Count == 0 && currentLevelItemIds != null && currentLevelItemIds.Count > 0)
            {
                return new AdaptiveItemDecision
                {
                    itemId = currentLevelItemIds[0],
                    scaffold = false,
                    reason = "fallback_current_level_order",
                    predictedSuccess = model.TargetSuccessProbability,
                };
            }
            if (legalItems.Count == 0)
            {
                return null;
            }

            List<IrtItem> exposureCapped = ApplyExposureCap(legalItems, exposureByItem, model.Thresholds.max_item_exposure);
            int wrongStreak = CountTrailing(recentResponses, 0);
            int correctStreak = CountTrailing(recentResponses, 1);

            IrtItem selected;
            string reason;
            bool scaffold = false;

            if (wrongStreak >= model.Thresholds.wrong_streak_scaffold)
            {
                selected = BestByPredictedSuccess(exposureCapped, theta, preferHigh: true);
                reason = "wrong_streak_same_level_scaffold";
                scaffold = true;
            }
            else if (correctStreak >= model.Thresholds.correct_streak_challenge)
            {
                List<IrtItem> unseenCandidates = PreferUnseen(exposureCapped, exposureByItem);
                selected = BestByPredictedSuccess(unseenCandidates, theta, preferHigh: false);
                reason = "correct_streak_same_level_challenge";
            }
            else
            {
                List<IrtItem> unseenCandidates = PreferUnseen(exposureCapped, exposureByItem);
                selected = ClosestToTarget(unseenCandidates, theta, model.TargetSuccessProbability);
                reason = "target_success_same_level";
            }

            return new AdaptiveItemDecision
            {
                itemId = selected.item_id,
                scaffold = scaffold,
                reason = reason,
                predictedSuccess = model.ProbabilityCorrect(theta, selected.beta),
            };
        }

        private List<IrtItem> PreferUnseen(List<IrtItem> items, IDictionary<string, int> exposureByItem)
        {
            if (exposureByItem == null)
            {
                return items;
            }
            List<IrtItem> unseen = new List<IrtItem>();
            foreach (IrtItem item in items)
            {
                int seen;
                if (!exposureByItem.TryGetValue(item.item_id, out seen) || seen == 0)
                {
                    unseen.Add(item);
                }
            }
            return unseen.Count > 0 ? unseen : items;
        }
        private List<IrtItem> ApplyExposureCap(List<IrtItem> items, IDictionary<string, int> exposureByItem, int maxExposure)
        {
            if (exposureByItem == null || maxExposure <= 0)
            {
                return items;
            }
            List<IrtItem> filtered = new List<IrtItem>();
            foreach (IrtItem item in items)
            {
                int seen;
                if (!exposureByItem.TryGetValue(item.item_id, out seen) || seen < maxExposure)
                {
                    filtered.Add(item);
                }
            }
            return filtered.Count > 0 ? filtered : items;
        }

        private IrtItem ClosestToTarget(List<IrtItem> items, float theta, float target)
        {
            IrtItem best = items[0];
            float bestDistance = Mathf.Abs(model.ProbabilityCorrect(theta, best.beta) - target);
            for (int i = 1; i < items.Count; i++)
            {
                float distance = Mathf.Abs(model.ProbabilityCorrect(theta, items[i].beta) - target);
                if (distance < bestDistance)
                {
                    best = items[i];
                    bestDistance = distance;
                }
            }
            return best;
        }

        private IrtItem BestByPredictedSuccess(List<IrtItem> items, float theta, bool preferHigh)
        {
            IrtItem best = items[0];
            float bestP = model.ProbabilityCorrect(theta, best.beta);
            for (int i = 1; i < items.Count; i++)
            {
                float p = model.ProbabilityCorrect(theta, items[i].beta);
                if ((preferHigh && p > bestP) || (!preferHigh && p < bestP))
                {
                    best = items[i];
                    bestP = p;
                }
            }
            return best;
        }

        private int CountTrailing(IList<AdaptiveResponse> responses, int targetCorrect)
        {
            if (responses == null)
            {
                return 0;
            }
            int count = 0;
            for (int i = responses.Count - 1; i >= 0; i--)
            {
                if (responses[i] == null || responses[i].correct != targetCorrect)
                {
                    break;
                }
                count++;
            }
            return count;
        }
    }
}