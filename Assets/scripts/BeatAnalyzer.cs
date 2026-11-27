using System;
using System.Collections.Generic;

/// <summary>
/// Finds the beats of a song (bass-heavy energy jumps), decides which beats become long tiles,
/// and finds loud sections where tunnels will appear. Pure maths, runs on a background thread.
/// </summary>
public static class BeatAnalyzer
{
    public class Settings
    {
        public float minOnsetGap = 0.30f;        // min seconds between two tiles (lower = harder)
        public float sensitivity = 1.30f;        // beat threshold vs local average (lower = more tiles)
        public float minHoldTime = 0.9f;         // shortest long tile
        public float maxHoldTime = 2.0f;         // longest long tile
        public float minLongTileSpacing = 7f;    // seconds between long tiles
        public float forceLongTileEvery = 16f;   // guarantee a long tile at least this often
        public float tunnelPercentile = 0.72f;   // loudest ~28% of the song can host tunnels
        public float minTunnelLength = 5f;
        public float maxTunnelLength = 12f;
        public float minTunnelSpacing = 10f;
        public float noTunnelFirstSeconds = 10f;
        public float noTunnelLastSeconds = 5f;
    }

    const int Hop = 512;

    public static SongAnalysis Analyze(float[] data, int channels, int sampleRate, float duration, Settings s)
    {
        var result = new SongAnalysis { duration = duration };
        int blocks = (data.Length / channels) / Hop;
        if (blocks < 200) return result;
        float hopSec = (float)Hop / sampleRate;

        // 1) Energy per block: full band + low band (one-pole low-pass to catch kicks and bass)
        var eFull = new float[blocks];
        var eLow = new float[blocks];
        float lp = 0f;
        const float a = 0.05f;
        for (int b = 0; b < blocks; b++)
        {
            double sf = 0, sl = 0;
            int start = b * Hop;
            for (int n = 0; n < Hop; n++)
            {
                int idx = (start + n) * channels;
                float x = 0f;
                for (int c = 0; c < channels; c++) x += data[idx + c];
                x /= channels;
                lp += a * (x - lp);
                sf += x * x;
                sl += lp * lp;
            }
            eFull[b] = (float)Math.Sqrt(sf / Hop);
            eLow[b] = (float)Math.Sqrt(sl / Hop);
        }

        // 2) Onset function = positive jumps of the log energy
        var o = new float[blocks];
        for (int b = 1; b < blocks; b++)
        {
            float dl = Comp(eLow[b]) - Comp(eLow[b - 1]);
            float df = Comp(eFull[b]) - Comp(eFull[b - 1]);
            o[b] = Math.Max(0f, dl) + 0.5f * Math.Max(0f, df);
        }

        // 3) Peak picking against a local average (about +-0.5s)
        double[] oPre = Prefix(o);
        int w = Math.Max(1, (int)(0.5f / hopSec));
        float minGapBlocks = s.minOnsetGap / hopSec;
        var peakIdx = new List<int>();
        var peakVal = new List<float>();
        for (int b = 2; b < blocks - 2; b++)
        {
            float v = o[b];
            if (v < o[b - 1] || v <= o[b + 1]) continue;
            float thr = MeanRange(oPre, b - w, b + w + 1) * s.sensitivity + 0.04f;
            if (v < thr) continue;
            int last = peakIdx.Count - 1;
            if (last >= 0 && b - peakIdx[last] < minGapBlocks)
            {
                if (v > peakVal[last]) { peakIdx[last] = b; peakVal[last] = v; }
                continue;
            }
            peakIdx.Add(b);
            peakVal.Add(v);
        }
        if (peakIdx.Count == 0) return result;

        var sorted = new List<float>(peakVal);
        sorted.Sort();
        float p90 = sorted[(int)(sorted.Count * 0.9f)];
        if (p90 <= 0f) p90 = 1f;

        // 4) Build onsets and decide which become long tiles (sustained energy after the beat)
        double[] ePre = Prefix(eFull);
        var eS = new float[blocks];
        for (int i = 0; i < blocks; i++) eS[i] = MeanRange(ePre, i - 2, i + 3);

        float lastLongEnd = 0f;
        int maxHoldBlocks = (int)(s.maxHoldTime / hopSec);
        for (int k = 0; k < peakIdx.Count; k++)
        {
            int i = peakIdx[k];
            float time = i * hopSec;
            float strength = Math.Min(1f, peakVal[k] / p90);
            float hold = 0f;
            float sinceLong = time - lastLongEnd;

            if (strength >= 0.4f && time >= 4f && time < duration - 3f && sinceLong >= s.minLongTileSpacing)
            {
                float peakE = 0f;
                for (int j = i; j < Math.Min(i + 4, blocks); j++) peakE = Math.Max(peakE, eS[j]);
                int e = i + 4;
                while (e < blocks && e - i < maxHoldBlocks && eS[e] >= peakE * 0.6f) e++;
                float sustain = (e - i) * hopSec;
                if (sustain >= s.minHoldTime) hold = sustain;
                else if (sinceLong >= s.forceLongTileEvery) hold = 1.3f;
            }
            if (hold > 0f) lastLongEnd = time + hold;

            result.onsets.Add(new Onset { time = time, strength = strength, holdTime = hold });
        }

        // 5) Tunnels: sections where the (1 second smoothed) loudness stays in the top percentile
        int w1 = Math.Max(1, (int)(0.5f / hopSec));
        var s1 = new float[blocks];
        for (int i = 0; i < blocks; i++) s1[i] = MeanRange(ePre, i - w1, i + w1 + 1);
        var sortedS = (float[])s1.Clone();
        Array.Sort(sortedS);
        float loudThr = sortedS[Math.Min(blocks - 1, (int)(blocks * s.tunnelPercentile))];

        var raw = new List<TunnelSection>();
        int runStart = -1;
        for (int b = 0; b <= blocks; b++)
        {
            bool loud = b < blocks && s1[b] > loudThr;
            if (loud && runStart < 0) runStart = b;
            else if (!loud && runStart >= 0)
            {
                raw.Add(new TunnelSection { startTime = runStart * hopSec, endTime = b * hopSec });
                runStart = -1;
            }
        }

        var merged = new List<TunnelSection>();
        foreach (var r in raw)
        {
            if (merged.Count > 0 && r.startTime - merged[merged.Count - 1].endTime < 1.5f)
                merged[merged.Count - 1].endTime = r.endTime;
            else
                merged.Add(r);
        }

        float lastEnd = -999f;
        foreach (var m in merged)
        {
            float st = Math.Max(m.startTime, s.noTunnelFirstSeconds);
            // snap the entrance to the nearest beat so it feels musical
            float best = 0.5f;
            foreach (var on in result.onsets)
            {
                float dd = Math.Abs(on.time - st);
                if (dd < best) { best = dd; st = on.time; }
            }
            float en = Math.Min(m.endTime, Math.Min(duration - s.noTunnelLastSeconds, st + s.maxTunnelLength));
            if (en - st < s.minTunnelLength) continue;
            if (st - lastEnd < s.minTunnelSpacing) continue;
            result.tunnels.Add(new TunnelSection { startTime = st, endTime = en });
            lastEnd = en;
        }

        return result;
    }

    static float Comp(float x) { return (float)Math.Log(1.0 + 100.0 * x); }

    static double[] Prefix(float[] a)
    {
        var p = new double[a.Length + 1];
        for (int i = 0; i < a.Length; i++) p[i + 1] = p[i] + a[i];
        return p;
    }

    // mean of a[lo .. hi-1]
    static float MeanRange(double[] p, int lo, int hi)
    {
        lo = Math.Max(0, lo);
        hi = Math.Min(p.Length - 1, hi);
        if (hi <= lo) return 0f;
        return (float)((p[hi] - p[lo]) / (hi - lo));
    }
}
