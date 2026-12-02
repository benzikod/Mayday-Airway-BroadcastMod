using System;
using System.Collections.Generic;
using System.Reflection;
using Mayday;
using Mirror;

namespace MaydayBroadcast;

/// <summary>
/// Custom-text broadcast.
///
/// Host: <see cref="Mayday.GameState.ServerBigMessage"/> directly; it fans out through the game's
/// own big-message client RPC, so arbitrary text reaches every client verbatim.
///
/// Remote client: the host is the only peer allowed to touch the notification feed, so a client
/// hands its text to the host over a raw Mirror message. Mirror frames every message as
/// <c>[ushort id][payload]</c> and dispatches it through <c>NetworkServer.handlers</c>, so we only
/// need to (a) pick a stable id, (b) put a reader delegate in that table on the host, and (c) write
/// the frame on the client. This avoids the Weaver (which a mod assembly cannot run), Harmony and
/// MonoMod - both unusable because the shipped runtime is a trimmed BCL.
///
/// Display: 1.0 turned the in-flight toast feed off (<c>NotifyRules.FeedOn</c> is permanently
/// false, so a gameplay toast is swallowed), which is why a broadcast never showed. The game's own
/// loud announcements no longer use that feed either - they go through
/// <see cref="Mayday.GameState.ServerBigMessage"/>, which fans out over a client RPC and drives the
/// HUD banner (<c>BigMessageWidget</c>, the popup used for "run begin", destinations, boss and
/// hijack events). We call that same native method, so the typed text appears as the game's own
/// big-message popup on every peer.
/// </summary>
internal static class ChatRelay
{
    /// <summary>Placeholder message type; only its name matters, Mirror derives the id from it.</summary>
    private struct BroadcastMessage : NetworkMessage { }

    /// <summary>Stable id shared by every peer (Mirror hashes the type name). Weaver-free.</summary>
    private static readonly ushort Id = NetworkMessages.GetId<BroadcastMessage>();

    /// <summary>Mirror's reliable channel; matches <c>Channels.Reliable</c>.</summary>
    private const int ReliableChannel = 0;

    /// <summary>How long a broadcast banner stays up (the widget clamps this to 1..15s).</summary>
    private const float BannerSeconds = 8f;

    /// <summary>Last text the relay accepted; diagnostics and the self-test read this.</summary>
    internal static string LastRelayed;

    private static readonly FieldInfo ServerHandlers = typeof(NetworkServer).GetField(
        "handlers", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);

    /// <summary>Raw <c>Send(ArraySegment&lt;byte&gt;, int)</c>; not exposed for a mod to call directly.</summary>
    private static readonly MethodInfo RawSend = typeof(NetworkConnection).GetMethod(
        "Send", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance, null,
        new[] { typeof(ArraySegment<byte>), typeof(int) }, null);

    internal static void Install()
    {
        BroadcastLog.Info($"relay: broadcast message id={Id}");
        EnsureServerHandler();
    }

    /// <summary>Ticked every frame: Mirror clears its handler table on session restarts.</summary>
    internal static void Tick()
    {
        if (NetworkServer.active)
            EnsureServerHandler();
    }

    private static void EnsureServerHandler()
    {
        var table = ServerHandlers?.GetValue(null) as Dictionary<ushort, NetworkMessageDelegate>;
        if (table == null)
        {
            BroadcastLog.Warn("relay: server handler table unavailable.");
            return;
        }

        if (table.ContainsKey(Id))
            return;

        table[Id] = OnServerMessage;
        BroadcastLog.Info("relay: server broadcast handler registered.");
    }

    /// <summary>Host side: a client's text arrived, fan it out to everyone.</summary>
    private static void OnServerMessage(NetworkConnection conn, NetworkReader reader, int channelId)
    {
        string text;
        try
        {
            text = reader.ReadString();
        }
        catch (Exception e)
        {
            BroadcastLog.Warn($"relay: malformed broadcast: {e.Message}");
            return;
        }

        Broadcast(text);
    }

    private static void Broadcast(string text)
    {
        if (string.IsNullOrEmpty(text))
            return;

        LastRelayed = text;

        try
        {
            // Native loud-announcement path: fans the text out to every client and drives the
            // big-message banner there (and here). An unknown key falls through Loc.T unchanged.
            var state = GameState.Instance;
            if (state != null)
                state.ServerBigMessage(text, BannerSeconds, new string[0]);
        }
        catch (Exception e)
        {
            BroadcastLog.Warn($"relay: broadcast failed: {e.Message}");
        }
    }

    /// <summary>Show <paramref name="text"/> as a native notification on every client.</summary>
    internal static bool Send(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return false;

        text = text.Trim();
        if (text.Length == 0)
            return false;

        // Host owns the server: broadcast straight away.
        if (NetworkServer.active)
        {
            Broadcast(text);
            return true;
        }

        // Remote client: raw Mirror message to the host.
        var conn = NetworkClient.connection;
        if (conn == null || RawSend == null)
            return false;

        try
        {
            var writer = new NetworkWriter();
            writer.WriteUShort(Id);
            writer.WriteString(text);
            RawSend.Invoke(conn, new object[] { writer.ToArraySegment(), ReliableChannel });
            return true;
        }
        catch (Exception e)
        {
            BroadcastLog.Warn($"relay: send failed: {e.Message}");
            return false;
        }
    }

    /// <summary>
    /// Developer check (only runs when launched with <c>-mdep-broadcast-selftest</c>): builds the
    /// exact client frame, feeds it to the registered host handler and confirms the text arrives.
    /// Proves the id, the frame layout and the handler wiring; Mirror's transport itself is left
    /// to the live game.
    /// </summary>
    internal static string SelfTest()
    {
        try
        {
            var table = ServerHandlers?.GetValue(null) as Dictionary<ushort, NetworkMessageDelegate>;
            if (table == null)
                return "FAIL: server handler table unavailable";
            if (!table.TryGetValue(Id, out var handler) || handler == null)
                return $"FAIL: no handler registered for id {Id}";
            if (RawSend == null)
                return "FAIL: raw Send(ArraySegment<byte>, int) missing";

            const string sentinel = "MDEP-BROADCAST-SELFTEST";
            var writer = new NetworkWriter();
            writer.WriteUShort(Id);
            writer.WriteString(sentinel);

            // Mirror's UnpackAndInvoke consumes the id before handing the reader to the handler,
            // so mirror that here: the handler itself only reads the payload.
            var reader = new NetworkReader(writer.ToArraySegment());
            if (reader.ReadUShort() != Id)
                return "FAIL: frame id mismatch";

            handler(null, reader, ReliableChannel);

            return LastRelayed == sentinel ? "PASS" : $"FAIL: host decoded '{LastRelayed}'";
        }
        catch (Exception e)
        {
            return "FAIL: " + e.Message;
        }
    }
}
