using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The centre line of the level: a flat path at world Y = 0 made of straight pieces and gentle curves.
/// Everything (jet, tiles, tunnels, camera) is placed with  Point(distance, x, y)  =
/// "this far along the path, x to the right, y up".
/// </summary>
public class TrackPath
{
    float spacing;
    Vector3[] _pos;
    Vector3[] _fwd;
    Vector3[] _right;
    public float Length { get; private set; }

    public static TrackPath Build(float totalLength, List<Turn> turns, float spacing = 2f)
    {
        var p = new TrackPath { spacing = spacing };
        int count = Mathf.CeilToInt(totalLength / spacing) + 2;
        p._pos = new Vector3[count];
        p._fwd = new Vector3[count];
        p._right = new Vector3[count];
        p.Length = (count - 1) * spacing;

        Vector3 cur = Vector3.zero;
        for (int i = 0; i < count; i++)
        {
            float d = i * spacing;
            float yaw = 0f;
            for (int k = 0; k < turns.Count; k++)
            {
                Turn t = turns[k];
                if (d <= t.startDist) break;
                float x = Mathf.Clamp01((d - t.startDist) / t.length);
                yaw += t.angleDeg * Mathf.SmoothStep(0f, 1f, x);
            }
            float rad = yaw * Mathf.Deg2Rad;
            Vector3 f = new Vector3(Mathf.Sin(rad), 0f, Mathf.Cos(rad));
            Vector3 r = new Vector3(Mathf.Cos(rad), 0f, -Mathf.Sin(rad));
            p._pos[i] = cur;
            p._fwd[i] = f;
            p._right[i] = r;
            cur += f * spacing;
        }
        return p;
    }

    public void Evaluate(float d, out Vector3 position, out Vector3 forward, out Vector3 right)
    {
        if (d <= 0f)
        {
            forward = _fwd[0]; right = _right[0];
            position = _pos[0] + forward * d;
            return;
        }
        if (d >= Length)
        {
            int l = _pos.Length - 1;
            forward = _fwd[l]; right = _right[l];
            position = _pos[l] + forward * (d - Length);
            return;
        }
        float f = d / spacing;
        int i = (int)f;
        float t = f - i;
        position = Vector3.Lerp(_pos[i], _pos[i + 1], t);
        forward = Vector3.Slerp(_fwd[i], _fwd[i + 1], t);
        right = Vector3.Slerp(_right[i], _right[i + 1], t);
    }

    public Vector3 Point(float d, float x, float y)
    {
        Evaluate(d, out Vector3 p, out Vector3 f, out Vector3 r);
        return p + r * x + Vector3.up * y;
    }
}
