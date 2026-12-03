using System.Collections.Generic;
using UnityEngine;

namespace BrickPanic
{
    /// <summary>Market stall (economy, Wong 2026-11-25). Its sell value grows by growthPerRound for every round it survives,
    /// and it sells for its full value. It is very fragile: a hard hit breaks it at once, and its material wears fast.
    /// It gives a risk choice: protect it for profit, or sell it early.</summary>
    public class Market : Gadget
    {
        [Tooltip("Value growth per survived round (0.4 = +40%). Default 0.4.")]
        public float growthPerRound = 0.4f;
        [Tooltip("A hit faster than this (m/s) breaks the market. Default 3.")]
        public float breakSpeed = 3f;
        [Tooltip("The market breaks when it tilts more than this many degrees. Default 35.")]
        public float breakTilt = 35f;

        public static readonly List<Market> All = new List<Market>();
        public int RoundsSurvived { get; private set; }
        public float Value => Mathf.Round(Def.price * Mathf.Pow(1f + growthPerRound, RoundsSurvived) * 10f) / 10f;

        void OnEnable() { All.Add(this); }
        void OnDisable() { All.Remove(this); }

        public override void OnImpact(float speed) { if (speed > breakSpeed) Shatter(1f); }

        void Update()
        {
            if (Block != null && Block.Body != null && !Block.Body.isKinematic && Vector3.Angle(transform.up, Vector3.up) > breakTilt) Shatter(1f);
        }

        /// <summary>After a round: every market that still stands is worth more.</summary>
        public static int SurviveAll()
        {
            int n = 0;
            foreach (var m in All)
            {
                if (m == null || m.Block == null) continue;
                m.RoundsSurvived++;
                n++;
                if (BPJuice.On)
                    for (int i = 0; i < 10; i++)
                        BrickFx.Emit(m.Block.Centre + Vector3.up * 0.6f, (Vector3.up * 2.5f + Random.insideUnitSphere), 0.8f, 0.3f,
                                     new Color(1f, 0.85f, 0.2f), new Color(1f, 0.85f, 0.2f, 0f), 1f, 0.6f, 1f);
            }
            return n;
        }

        public override float SellValue(float refund) => Value;

        public override string Status() => $"Survived {RoundsSurvived} rounds. Sells for ${Value:0.#} (+{growthPerRound * 100f:0}% per round). Breaks easily!";
    }
}
