using System;
using System.Collections.Generic;

namespace Optimizer {
    /// <summary>
    /// Pure CIS checklist scoring (P1 unit-test extraction, 2026-12-19).
    /// Score = PASS / applicable items x 100; N/A items (service not
    /// installed or probe error) are excluded from the denominator and
    /// never counted as PASS; every applicable item has equal weight
    /// because the app data records no CIS scored/not-scored flag or
    /// per-item weight (see CisBenchmarkHelper.ScoreMethodology). This
    /// is an app score over the probed controls only, not a full CIS
    /// Benchmark score or compliance claim. No registry/service/WMI
    /// access here, so Optimizer.Tests links this file directly;
    /// CisBenchmarkHelper.ComputeScore delegates to it.
    /// </summary>
    internal struct CisScoreInput {
        internal string Level;          // "L1" or "L2"
        internal bool IsCompliant;
        internal bool IsNotApplicable;
    }

    internal sealed class CisScoreResult {
        internal int Total;
        internal int Applicable;
        internal int Pass;
        internal int Fail;
        internal int NotApplicable;
        internal int Percent;
        internal double PerItemWeightPercent;
        internal int Level1Pass;
        internal int Level1Applicable;
        internal int Level2Pass;
        internal int Level2Applicable;
        // P2: Microsoft baseline/security settings (Level "MS"),
        // labelled honestly - no CIS ID is claimed for them.
        internal int MicrosoftPass;
        internal int MicrosoftApplicable;
    }

    internal static class CisScoreHelper {
        internal static CisScoreResult Compute(IList<CisScoreInput> controls)
        {
            CisScoreResult score = new CisScoreResult();
            if (controls == null) return score;
            score.Total = controls.Count;
            foreach (CisScoreInput c in controls)
            {
                if (c.IsNotApplicable) { score.NotApplicable++; continue; }
                score.Applicable++;
                if (c.IsCompliant) score.Pass++; else score.Fail++;
                if (c.Level == "L1")
                {
                    score.Level1Applicable++;
                    if (c.IsCompliant) score.Level1Pass++;
                }
                else if (c.Level == "L2")
                {
                    score.Level2Applicable++;
                    if (c.IsCompliant) score.Level2Pass++;
                }
                else if (c.Level == "MS")
                {
                    score.MicrosoftApplicable++;
                    if (c.IsCompliant) score.MicrosoftPass++;
                }
            }
            score.Percent = score.Applicable > 0
                ? (int)Math.Round(score.Pass * 100.0 / score.Applicable) : 0;
            score.PerItemWeightPercent = score.Applicable > 0
                ? 100.0 / score.Applicable : 0;
            return score;
        }
    }
}
