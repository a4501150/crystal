#nullable enable
using System.Collections.Concurrent;
using System.Threading.Channels;
using Server.MirEnvir;
using Server.MirNetwork;
using Server.MirObjects;
using S = ServerPackets;

namespace Server.MirActors;

/// <summary>
/// Actor-owned routing entry for one online character. Owned by the SocialActor loop;
/// the Connection reference is the only member read from other threads (atomic reference).
/// </summary>
public sealed class SocialPlayerEntry
{
    public string Name { get; set; } = string.Empty;
    public string? GuildName { get; set; }
    public MirConnection? Connection { get; set; }
    public int MapIndex { get; set; }
    public string MapTitle { get; set; } = string.Empty;
}

/// <summary>
/// Dedicated single-threaded social router. Owns the character -> connection / map routing
/// tables and fans out whisper, broadcast, guild and group chat traffic. All state mutation
/// happens on the actor loop; lock-free lookups are served from ConcurrentDictionary mirrors.
/// </summary>
public sealed class SocialActor : IDisposable
{
    private readonly Channel<ISocialMessage> _channel =
        Channel.CreateUnbounded<ISocialMessage>(new UnboundedChannelOptions { SingleReader = true, SingleWriter = false });

    // Actor-owned tables: CharacterIndex -> entry, Name -> CharacterIndex, CharacterIndex -> MapIndex.
    private readonly ConcurrentDictionary<int, SocialPlayerEntry> _players = new();
    private readonly ConcurrentDictionary<string, int> _nameToIndex = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<int, int> _mapIndexByCharacter = new();

    private readonly CancellationTokenSource _disposeCts = new();
    private Task? _loopTask;
    private long _onlineCount;
    private int _started;
    private int _disposed;

    /// <summary>Number of currently registered online characters.</summary>
    public int OnlineCount => (int)Interlocked.Read(ref _onlineCount);

    /// <summary>Lock-free lookup of the map a character currently occupies.</summary>
    public bool TryGetPlayerMapIndex(int characterIndex, out int mapIndex)
    {
        return _mapIndexByCharacter.TryGetValue(characterIndex, out mapIndex);
    }

    /// <summary>Lock-free lookup of a character's live connection by name.</summary>
    public bool TryGetPlayerConnection(string name, out MirConnection? connection, out int characterIndex)
    {
        connection = null;
        characterIndex = 0;

        if (string.IsNullOrEmpty(name)) return false;
        if (!_nameToIndex.TryGetValue(name, out characterIndex)) return false;
        if (!_players.TryGetValue(characterIndex, out var entry) || entry.Connection == null) return false;

        connection = entry.Connection;
        return true;
    }

    public void Start()
    {
        if (Interlocked.Exchange(ref _started, 1) != 0) return;

        _loopTask = Task.Run(() => RunAsync(_disposeCts.Token));
    }

    public void Post(ISocialMessage message)
    {
        if (!_channel.Writer.TryWrite(message))
            MessageQueue.Instance.Enqueue($"SocialActor: message dropped ({message.GetType().Name}) - actor is shutting down.");
    }

    /// <summary>Completes the channel writer and awaits a FULL drain of pending messages.</summary>
    public async Task StopAsync(CancellationToken ct = default)
    {
        _channel.Writer.TryComplete();

        using (ct.Register(static state => ((CancellationTokenSource)state!).Cancel(), _disposeCts))
        {
            if (_loopTask != null)
            {
                try
                {
                    await _loopTask.ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    // Hard cancellation requested; pending messages were dropped.
                }
            }
        }
    }

    private async Task RunAsync(CancellationToken token)
    {
        try
        {
            await foreach (var message in _channel.Reader.ReadAllAsync(token).ConfigureAwait(false))
            {
                try
                {
                    Handle(message);
                }
                catch (Exception ex)
                {
                    MessageQueue.Instance.Enqueue(ex);
                }
            }
        }
        catch (OperationCanceledException)
        {
            // Actor disposed while draining.
        }
        catch (Exception ex)
        {
            MessageQueue.Instance.Enqueue(ex);
        }
    }

    private void Handle(ISocialMessage message)
    {
        switch (message)
        {
            case SocialRegisterPlayerMessage register:
                HandleRegister(register);
                break;
            case SocialUnregisterPlayerMessage unregister:
                HandleUnregister(unregister);
                break;
            case SocialUpdatePlayerMapMessage update:
                HandleUpdateMap(update);
                break;
            case SocialWhisperMessage whisper:
                HandleWhisper(whisper);
                break;
            case SocialBroadcastMessage broadcast:
                HandleBroadcast(broadcast);
                break;
            case SocialGuildChatMessage guildChat:
                HandleGuildChat(guildChat);
                break;
            case SocialGroupChatMessage groupChat:
                HandleGroupChat(groupChat);
                break;
            case SocialGroupMapSyncMessage groupMapSync:
                HandleGroupMapSync(groupMapSync);
                break;
            case SocialCallbackMessage callback:
                callback.Callback();
                break;
            default:
                MessageQueue.Instance.Enqueue($"SocialActor: unhandled message type {message.GetType().Name}.");
                break;
        }
    }

    private void HandleRegister(SocialRegisterPlayerMessage message)
    {
        var entry = new SocialPlayerEntry
        {
            Name = message.Name,
            GuildName = message.GuildName,
            Connection = message.Connection,
            MapIndex = message.MapIndex,
        };

        if (_players.TryGetValue(message.CharacterIndex, out var existing))
        {
            // Re-registration (e.g. reconnect): drop a stale name mapping first.
            if (!string.Equals(existing.Name, entry.Name, StringComparison.OrdinalIgnoreCase) &&
                _nameToIndex.TryGetValue(existing.Name, out var mapped) && mapped == message.CharacterIndex)
            {
                _nameToIndex.TryRemove(new KeyValuePair<string, int>(existing.Name, mapped));
            }

            _players[message.CharacterIndex] = entry;
        }
        else
        {
            _players[message.CharacterIndex] = entry;
            Interlocked.Increment(ref _onlineCount);
        }

        _nameToIndex[entry.Name] = message.CharacterIndex;
        _mapIndexByCharacter[message.CharacterIndex] = message.MapIndex;
    }

    private void HandleUnregister(SocialUnregisterPlayerMessage message)
    {
        if (!_players.TryRemove(message.CharacterIndex, out var entry)) return;

        if (_nameToIndex.TryGetValue(entry.Name, out var mapped) && mapped == message.CharacterIndex)
            _nameToIndex.TryRemove(new KeyValuePair<string, int>(entry.Name, mapped));

        _mapIndexByCharacter.TryRemove(new KeyValuePair<int, int>(message.CharacterIndex, entry.MapIndex));

        Interlocked.Decrement(ref _onlineCount);
        entry.Connection = null;
    }

    private void HandleUpdateMap(SocialUpdatePlayerMapMessage message)
    {
        if (!_players.TryGetValue(message.CharacterIndex, out var entry)) return;

        entry.MapIndex = message.MapIndex;
        entry.MapTitle = message.MapTitle;
        _mapIndexByCharacter[message.CharacterIndex] = message.MapIndex;
    }

    private void HandleWhisper(SocialWhisperMessage message)
    {
        var senderConnection = _players.TryGetValue(message.SenderCharIndex, out var sender)
            ? sender.Connection
            : null;

        if (_nameToIndex.TryGetValue(message.TargetName, out var targetIndex) &&
            _players.TryGetValue(targetIndex, out var target) &&
            target.Connection != null)
        {
            target.Connection.Enqueue(new S.Chat
            {
                Message = $"{message.SenderName}=>{message.Text}",
                Type = ChatType.WhisperIn,
            });

            senderConnection?.Enqueue(new S.Chat
            {
                Message = $"/{message.TargetName} {message.Text}",
                Type = ChatType.WhisperOut,
            });
        }
        else
        {
            senderConnection?.Enqueue(new S.Chat
            {
                Message = GameLanguage.ServerTextMap.GetLocalization(ServerTextKeys.CouldNotFindPlayer, message.TargetName),
                Type = ChatType.Hint,
            });
        }
    }

    private void HandleBroadcast(SocialBroadcastMessage message)
    {
        foreach (var pair in _players)
        {
            if (message.ExcludeCharacterIndex.HasValue && pair.Key == message.ExcludeCharacterIndex.Value) continue;

            pair.Value.Connection?.Enqueue(message.Packet);
        }
    }

    private void HandleGuildChat(SocialGuildChatMessage message)
    {
        var guild = Envir.Main.GetGuild(message.GuildIndex);
        if (guild == null)
        {
            MessageQueue.Instance.Enqueue($"SocialActor: guild chat for unknown guild index {message.GuildIndex} dropped.");
            return;
        }

        // Index-based walk mirrors GuildObject.SendServerPacket; MirConnection.Enqueue is ConcurrentQueue-backed,
        // so enqueueing from this thread is safe.
        for (var i = 0; i < guild.Ranks.Count; i++)
        {
            var members = guild.Ranks[i].Members;

            for (var j = 0; j < members.Count; j++)
            {
                if (members[j].Player is not PlayerObject player) continue;

                player.Enqueue(message.Packet);
            }
        }
    }

    private void HandleGroupChat(SocialGroupChatMessage message)
    {
        foreach (var characterIndex in message.MemberCharIndices)
        {
            if (!_players.TryGetValue(characterIndex, out var entry)) continue;

            entry.Connection?.Enqueue(message.Packet);
        }
    }

    private void HandleGroupMapSync(SocialGroupMapSyncMessage message)
    {
        foreach (var characterIndex in message.MemberCharIndices)
        {
            if (!_players.TryGetValue(characterIndex, out var entry) || entry.Connection == null) continue;

            // Fresh packet per recipient: WritePacket runs on each connection's send thread.
            entry.Connection.Enqueue(new S.GroupMembersMap
            {
                PlayerName = message.MemberName,
                PlayerMap = message.MapTitle,
            });
        }
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0) return;

        _channel.Writer.TryComplete();
        _disposeCts.Cancel();
    }
}
