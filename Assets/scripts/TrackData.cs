using System.Collections.Generic;
using UnityEngine;

public enum TrackObjectType { Tile, LongTile, Tunnel }
public enum ObjectState { Pending, Active, Hit, Missed }

/// <summary>One detected beat in the song.</summary>
public class Onset
{
    public float time;      // seconds in the song
    public float strength;  // 0..1 (relative loudness of the beat)
    public float holdTime;  // > 0 means this beat becomes a LONG tile of that duration
}

public class TunnelSection
{
    public float startTime;
    public float endTime;
}

/// <summary>Result of the music analysis.</summary>
public class SongAnalysis
{
    public float duration;
    public List<Onset> onsets = new List<Onset>();
    public List<TunnelSection> tunnels = new List<TunnelSection>();
}

/// <summary>Something placed on the track: a tile, a long tile or a tunnel.</summary>
public class TrackObject
{
    public TrackObjectType type;
    public ObjectState state = ObjectState.Pending;
    public float startDist;     // distance along the path where it starts
    public float endDist;       // distance where it ends (same as start for a normal tile)
    public Vector2 center;      // position in the road cross-section (x = left/right, y = up/down)
    public Vector2 halfSize;    // half width / half height (tile size or tunnel opening)
    public GameObject visual;   // filled by TrackSpawner
}

/// <summary>A gentle curve in the road.</summary>
public struct Turn
{
    public float startDist;
    public float length;
    public float angleDeg;      // positive = right, negative = left
}

/// <summary>All the numbers you can tweak for the level, editable in the GameManager inspector.</summary>
[System.Serializable]
public class LevelSettings
{
    [Header("Speed")]
    public float speed = 65f;               // units per second the jet travels forward
    public float leadInSeconds = 3f;        // countdown before the music starts

    [Header("Jet")]
    public float jetSpeedX = 26f;           // left/right speed
    public float jetSpeedY = 18f;           // up/down speed
    public float jetRadius = 0.7f;          // used for tunnel wall collisions

    [Header("Road (area the jet can fly in)")]
    public float roadHalfWidth = 10f;
    public float roadHalfHeight = 5f;

    [Header("Tiles")]
    public float tileHalfWidth = 2.5f;
    public float tileHalfHeight = 1.8f;
    public float longTileScale = 1.2f;      // long tiles are a bit bigger = easier to hold
    public float hitPadding = 0.5f;         // forgiveness when checking if you hit a tile
    public float reachFactor = 0.7f;        // how far apart consecutive tiles can be (lower = easier)

    [Header("Tunnels (opening the jet must stay inside)")]
    public float tunnelHalfWidth = 8f;      // narrower than the road, so you have to line up
    public float tunnelHalfHeight = 4f;

    [Header("Corners")]
    public float firstTurnAfterSeconds = 6f;
    public float minSecondsBetweenTurns = 7f;
    public float turnDurationMin = 2.5f;
    public float turnDurationMax = 4f;
    public float turnAngleMin = 30f;
    public float turnAngleMax = 55f;
    public float maxTotalYaw = 100f;        // keeps the track from looping back on itself
    public float cornerTileBias = 0.8f;     // tiles lean into the corner (0 = no lean)
}
