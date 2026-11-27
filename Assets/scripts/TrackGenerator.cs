using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Turns the music analysis into a level: curves in the road + a list of tiles / long tiles / tunnels,
/// each placed at  distance = (leadIn + songTime) * speed  so the jet reaches it exactly on the beat.
/// </summary>
public static class TrackGenerator
{
    public static void Build(SongAnalysis a, LevelSettings L, int seed,
                             out TrackPath path, out List<TrackObject> objects)
    {
        var rng = new System.Random(seed);

        // ---- 1) Curves, started on strong beats ----
        var turns = new List<Turn>();
        float nextAllowed = L.firstTurnAfterSeconds;
        float cum = 0f, lastSign = 1f;
        foreach (Onset o in a.onsets)
        {
            if (o.strength < 0.85f || o.time < nextAllowed) continue;
            float dur = R(rng, L.turnDurationMin, L.turnDurationMax);
            if (o.time + dur > a.duration - 2f) break;
            float sign = rng.NextDouble() < 0.7 ? -lastSign : lastSign;
            float ang = R(rng, L.turnAngleMin, L.turnAngleMax);
            if (Mathf.Abs(cum + sign * ang) > L.maxTotalYaw) sign = -sign;
            cum += sign * ang;
            lastSign = sign;
            turns.Add(new Turn
            {
                startDist = (L.leadInSeconds + o.time) * L.speed,
                length = dur * L.speed,
                angleDeg = sign * ang
            });
            nextAllowed = o.time + dur + L.minSecondsBetweenTurns;
        }

        float totalLength = (L.leadInSeconds + a.duration + 8f) * L.speed + 300f;
        path = TrackPath.Build(totalLength, turns);

        // ---- 2) Objects ----
        objects = new List<TrackObject>();

        foreach (TunnelSection t in a.tunnels)
        {
            objects.Add(new TrackObject
            {
                type = TrackObjectType.Tunnel,
                startDist = (L.leadInSeconds + t.startTime) * L.speed,
                endDist = (L.leadInSeconds + t.endTime) * L.speed,
                center = Vector2.zero,
                halfSize = new Vector2(L.tunnelHalfWidth, L.tunnelHalfHeight)
            });
        }

        float prevX = 0f, prevY = 0f, prevT = 0f;
        foreach (Onset o in a.onsets)
        {
            if (o.time < prevT + 0.05f) continue;   // inside the previous long tile

            bool isLong = o.holdTime > 0f;
            bool inZone = InTunnelZone(a, o.time);
            float hw = inZone ? L.tunnelHalfWidth : L.roadHalfWidth;
            float hh = inZone ? L.tunnelHalfHeight : L.roadHalfHeight;
            float scale = isLong ? L.longTileScale : 1f;
            float thw = L.tileHalfWidth * scale;
            float thh = L.tileHalfHeight * scale;
            float limX = Mathf.Max(0f, hw - thw);
            float limY = Mathf.Max(0f, hh - thh);

            // how far the jet can realistically travel since the previous tile
            float dt = Mathf.Max(0.05f, o.time - prevT);
            float reachX = L.jetSpeedX * dt * L.reachFactor + thw;
            float reachY = L.jetSpeedY * dt * L.reachFactor + thh;

            float d = (L.leadInSeconds + o.time) * L.speed;
            float vary = 0.4f + 0.6f * o.strength;

            float x = prevX + R(rng, -reachX, reachX) * vary;
            float y = prevY + R(rng, -reachY, reachY) * vary;
            x = Mathf.Lerp(x, 0f, 0.1f);
            y = Mathf.Lerp(y, 0f, 0.15f);

            // in a corner the tiles lean into the turn, so you have to steer into it
            float bias = CornerBias(d, turns);
            if (Mathf.Abs(bias) > 0.01f)
                x = Mathf.Lerp(x, bias * limX * L.cornerTileBias, Mathf.Abs(bias) * 0.7f);

            x = Mathf.Clamp(x, prevX - reachX, prevX + reachX);
            y = Mathf.Clamp(y, prevY - reachY, prevY + reachY);
            x = Mathf.Clamp(x, -limX, limX);
            y = Mathf.Clamp(y, -limY, limY);

            objects.Add(new TrackObject
            {
                type = isLong ? TrackObjectType.LongTile : TrackObjectType.Tile,
                startDist = d,
                endDist = isLong ? (L.leadInSeconds + o.time + o.holdTime) * L.speed : d,
                center = new Vector2(x, y),
                halfSize = new Vector2(thw, thh)
            });

            prevX = x;
            prevY = y;
            prevT = o.time + (isLong ? o.holdTime : 0f);
        }

        objects.Sort((p, q) => p.startDist.CompareTo(q.startDist));
    }

    // tunnels need the jet centred, so tiles shrink their range 1 second before a tunnel starts
    static bool InTunnelZone(SongAnalysis a, float t)
    {
        foreach (TunnelSection s in a.tunnels)
            if (t >= s.startTime - 1f && t <= s.endTime) return true;
        return false;
    }

    static float CornerBias(float d, List<Turn> turns)
    {
        float b = 0f;
        for (int i = 0; i < turns.Count; i++)
        {
            Turn t = turns[i];
            if (d < t.startDist || d > t.startDist + t.length) continue;
            float x = (d - t.startDist) / t.length;
            b += Mathf.Sign(t.angleDeg) * Mathf.Sin(x * Mathf.PI);
        }
        return Mathf.Clamp(b, -1f, 1f);
    }

    static float R(System.Random rng, float a, float b)
    {
        return a + (float)rng.NextDouble() * (b - a);
    }
}
