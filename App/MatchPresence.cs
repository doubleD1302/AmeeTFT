using System.Globalization;
using System.IO;
using System.Text;

namespace TftDesk;

// The standalone TFT client keeps the same HWND from the lobby through the end screen.
// Only consume state transitions. Do not retain game events or write log content to disk.
sealed class MatchPresence(string? path = null)
{
    readonly string file = path ?? Path.Combine(Environment.GetFolderPath(
        Environment.SpecialFolder.LocalApplicationData), "TFT", "Saved", "Logs", "TFT.log");
    long offset, lastRead;
    DateTime opened;
    bool pendingTockers;
    public bool Tockers { get; private set; }
    public int TockersMatches { get; private set; }
    public bool InGame { get; private set; }
    public int Match { get; private set; }
    public bool Available { get; private set; }

    public void Refresh(DateTime started)
    {
        try
        {
            using var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var reader = new StreamReader(stream, Encoding.UTF8);
            var header = reader.ReadLine();
            const string prefix = "Log file open, ";
            if (header == null || !header.StartsWith(prefix, StringComparison.Ordinal) ||
                !DateTime.TryParseExact(header.AsSpan(prefix.Length), "MM/dd/yy HH:mm:ss",
                    CultureInfo.InvariantCulture, DateTimeStyles.None, out var stamp) ||
                stamp < started.AddSeconds(-2))
            {
                Reset();
                return;
            }
            long length = stream.Length;
            if (stamp != opened || length < offset) Reset();
            opened = stamp;
            Available = true;
            lastRead = Environment.TickCount64;
            if (length == offset) return;
            // Keep incomplete lines on disk until the game appends their newline.
            stream.Position = offset;
            Span<byte> buffer = stackalloc byte[8192];
            long start = offset;
            while (start < length)
            {
                int count = stream.Read(buffer[..(int)Math.Min(length - start, buffer.Length)]);
                if (count == 0) break;
                var bytes = buffer[..count];
                int end = bytes.LastIndexOf((byte)'\n');
                if (end < 0)
                {
                    // An oversized diagnostic line cannot be a lobby transition.
                    if (count < buffer.Length) break;
                    start += count;
                }
                else
                {
                    int from = 0;
                    while (from <= end)
                    {
                        int to = from + bytes[from..].IndexOf((byte)'\n');
                        var line = bytes[from..to];
                        Observe(line);
                        from = to + 1;
                    }
                    start += end + 1;
                    stream.Position = start;
                }
                offset = start;
            }
        }
        // A short sharing violation during a log flush is not a match boundary.
        catch (IOException e) when ((e.HResult & 0xffff) is 32 or 33 && Available &&
            opened >= started.AddSeconds(-2) && Environment.TickCount64 - lastRead < 900) { }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Reset(); }
    }
    void Observe(ReadOnlySpan<byte> line)
    {
        // Lobby_Tockers and preloaded Tockers assets also occur outside trials.
        // Only the mode of the map being loaded can qualify the subsequent InGame event.
        if (!InGame && line.IndexOf("Game: /Mode_Tockers"u8) >= 0 && line.IndexOf("/Modes/BP_Mode_Tockers_"u8) >= 0)
        {
            pendingTockers = true;
            return;
        }
        if (line.IndexOf("Entering LobbyState[ETFTLobbyState::"u8) >= 0 && line.IndexOf("TFT: [Client]"u8) >= 0)
        {
            if (line.IndexOf("Entering LobbyState[ETFTLobbyState::InGame]"u8) >= 0)
            {
                if (!InGame)
                {
                    InGame = true;
                    Match++;
                    Tockers = pendingTockers;
                    if (Tockers) TockersMatches++;
                }
                pendingTockers = false;
                return;
            }
            EndMatch();
        }
        else if (line.IndexOf("Exiting LobbyState[ETFTLobbyState::InGame]"u8) >= 0 ||
                 line.IndexOf("LogLoad: LoadMap: /Mode_Bootstrap/Bootstrap"u8) >= 0 ||
                 line.IndexOf("LogExit:"u8) >= 0)
            EndMatch();
    }
    void EndMatch() => pendingTockers = Tockers = InGame = false;
    void Reset()
    {
        EndMatch();
        Available = false;
        opened = default;
        offset = 0;
    }
}
