using System;
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.Networking;

/// <summary>Loads an mp3 / wav / ogg file from disk at runtime.</summary>
public static class SongLoader
{
    public static IEnumerator Load(string path, Action<AudioClip> onDone)
    {
        if (!File.Exists(path))
        {
            Debug.LogError("[SongLoader] File not found: " + path);
            onDone(null);
            yield break;
        }

        AudioType type = AudioType.MPEG;
        string ext = Path.GetExtension(path).ToLowerInvariant();
        if (ext == ".wav") type = AudioType.WAV;
        else if (ext == ".ogg") type = AudioType.OGGVORBIS;

        string uri = new Uri(path).AbsoluteUri;
        using (UnityWebRequest req = UnityWebRequestMultimedia.GetAudioClip(uri, type))
        {
            yield return req.SendWebRequest();

            if (req.result != UnityWebRequest.Result.Success)
            {
                Debug.LogError("[SongLoader] Could not load song: " + req.error);
                onDone(null);
                yield break;
            }

            AudioClip clip = DownloadHandlerAudioClip.GetContent(req);
            clip.name = Path.GetFileNameWithoutExtension(path);
            onDone(clip);
        }
    }
}
