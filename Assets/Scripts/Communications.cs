using System;
using System.Collections.Generic;
using UnityEngine;

public sealed class CommunicationRecord
{
    public string Id { get; }
    public string Sender { get; }
    public string Title { get; }
    public string Text { get; }
    public AudioClip AudioClip { get; }
    public bool IsRead { get; internal set; }

    internal CommunicationRecord(string id, string sender, string title, string text, AudioClip clip)
    {
        Id = id;
        Sender = sender ?? "";
        Title = title;
        Text = text ?? "";
        AudioClip = clip;
    }
}

/// <summary>Data-driven communications retained across scenes for the current play session.</summary>
public static class Communications
{
    private static readonly List<CommunicationRecord> records = new List<CommunicationRecord>();
    public static IReadOnlyList<CommunicationRecord> Archive { get; } = records.AsReadOnly();
    public static event Action<CommunicationRecord> Received;
    public static event Action Changed;
    public static int UnreadCount
    {
        get
        {
            int count = 0;
            foreach (CommunicationRecord record in records)
                if (!record.IsRead) count++;
            return count;
        }
    }

    public static CommunicationRecord Receive(CommunicationLog log)
    {
        if (log == null) throw new ArgumentNullException(nameof(log));
        return Receive(log.id, log.sender, log.title, log.text, log.audioClip);
    }

    public static CommunicationRecord Receive(string id, string sender, string title, string text, AudioClip clip = null)
    {
        if (string.IsNullOrWhiteSpace(id)) throw new ArgumentException("A communication needs a stable ID.", nameof(id));
        if (string.IsNullOrWhiteSpace(title)) throw new ArgumentException("A communication needs a title.", nameof(title));
        if (string.IsNullOrWhiteSpace(text) && clip == null)
            throw new ArgumentException("A communication needs text or an audio clip.", nameof(text));
        CommunicationRecord existing = Find(id);
        if (existing != null) return existing;
        CommunicationRecord record = new CommunicationRecord(id, sender, title, text, clip);
        records.Add(record);
        Changed?.Invoke();
        Received?.Invoke(record);
        return record;
    }

    public static CommunicationRecord Find(string id) => records.Find(record => record.Id == id);

    public static void MarkRead(string id)
    {
        CommunicationRecord record = Find(id);
        if (record == null || record.IsRead) return;
        record.IsRead = true;
        Changed?.Invoke();
    }

    /// <summary>Call when starting a new game if that game should discard the current session's logs.</summary>
    public static void ClearArchive()
    {
        records.Clear();
        Changed?.Invoke();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetSession()
    {
        records.Clear();
        Received = null;
        Changed = null;
    }
}
