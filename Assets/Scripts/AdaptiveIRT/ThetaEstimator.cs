using System;
using System.Collections.Generic;
using UnityEngine;

namespace AdaptiveIRT
{
    [Serializable]
    public sealed class AdaptiveResponse
    {
        public string taskKey;
        public string abilityGroup;
        public string itemId;
        public int level;
        public int correct;
        public bool scaffolded;
        public float responseTime;
        public long unixTimeSeconds;
    }

    public sealed class ThetaEstimator
    {
        private readonly IrtModel model;
        private readonly float priorVariance;
        private readonly int minResponses;
        private readonly float scaffoldBetaDelta;

        public ThetaEstimator(IrtModel model, float priorVariance = 4f, int minResponses = 3, float scaffoldBetaDelta = 0.75f)
        {
            this.model = model;
            this.priorVariance = Mathf.Max(0.001f, priorVariance);
            this.minResponses = Mathf.Max(0, minResponses);
            this.scaffoldBetaDelta = Mathf.Max(0f, scaffoldBetaDelta);
        }

        public float EstimateTheta(string taskKey, IList<AdaptiveResponse> responses, float priorTheta)
        {
            if (responses == null || responses.Count < minResponses)
            {
                return priorTheta;
            }

            List<float> betas = new List<float>();
            List<int> correct = new List<int>();
            foreach (AdaptiveResponse response in responses)
            {
                if (response == null || response.taskKey != taskKey)
                {
                    continue;
                }
                IrtItem item;
                if (!model.TryGetItem(taskKey, response.itemId, out item))
                {
                    continue;
                }
                betas.Add(response.scaffolded ? item.beta - scaffoldBetaDelta : item.beta);
                correct.Add(response.correct > 0 ? 1 : 0);
            }

            if (betas.Count < minResponses)
            {
                return priorTheta;
            }

            float theta = priorTheta;
            for (int step = 0; step < 20; step++)
            {
                float grad = -(theta - priorTheta) / priorVariance;
                float hess = -1f / priorVariance;
                for (int i = 0; i < betas.Count; i++)
                {
                    float p = model.ProbabilityCorrect(theta, betas[i]);
                    grad += correct[i] - p;
                    hess -= p * (1f - p);
                }
                if (Mathf.Abs(hess) < 0.000001f)
                {
                    break;
                }
                theta -= grad / hess;
                theta = Mathf.Clamp(theta, model.ThetaMin, model.ThetaMax);
            }
            return theta;
        }
    }
}
