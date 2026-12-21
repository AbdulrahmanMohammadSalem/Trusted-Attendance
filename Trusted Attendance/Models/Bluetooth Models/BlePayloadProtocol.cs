#nullable enable
using System.Buffers.Binary;
using System.Text;

namespace Trusted_Attendance.Models.Bluetooth_Models;

/// <summary>
/// Wire format shared by the broadcaster (host) and the scanner (joiner).
///
/// Design rules (all of them exist because of how Bluetooth.Maui 4.0.27 + Android behave):
///  * Every single ATT value that travels in either direction is at most <see cref="MaxAttPayload"/> (20) bytes.
///    That is the largest payload that fits in ONE packet at the default ATT MTU of 23 (MTU - 3), and it is
///    shorter than a full read response (MTU - 1 = 22), so the client never starts a "long read" (read-blob) and the
///    host never receives a "prepared write". The library's server side ignores ATT offsets, so long reads/writes
///    cannot be made to work reliably; this protocol never needs them and therefore does not depend on the MTU.
///  * Anything longer than that (session name, student name) is split into numbered chunks: [index][count][payload].
///  * Text is always validated as strict UTF-8 after reassembly, and the session name additionally carries
///    its byte length and a checksum, so a corrupted read can never be mistaken for valid data.
/// </summary>
internal static class BlePayloadProtocol {
    public const byte ProtocolVersion = 1;

    /// <summary>Largest value we ever put in a single read response / write request (MTU 23 - 3 bytes of ATT header).</summary>
    public const int MaxAttPayload = 20;
    public const int ChunkHeaderLength = 2;
    public const int ChunkPayloadLength = MaxAttPayload - ChunkHeaderLength; // 18

    public const int MaxSessionNameBytes = 180;
    public const int MaxStudentNameBytes = 180;

    public const int InfoLength = 16;

    private static readonly UTF8Encoding StrictUtf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    // ───────────────────────────── Session info (fixed 16 bytes, little endian) ─────────────────────────────
    // [0]      protocol version
    // [1]      flags (bit 0 = the READING client is already registered in this session)
    // [2..5]   host id (int32)
    // [6..9]   session id (int32)
    // [10..11] session name length in UTF-8 bytes (uint16)
    // [12..15] FNV-1a 32 checksum of the session name bytes (uint32)

    public readonly record struct SessionInfo(int HostId, int SessionId, bool AlreadyJoined, ushort NameLength, uint NameChecksum);

    public static byte[] EncodeInfo(int hostId, int sessionId, bool alreadyJoined, ushort nameLength, uint nameChecksum) {
        var buffer = new byte[InfoLength];

        buffer[0] = ProtocolVersion;
        buffer[1] = alreadyJoined ? (byte) 1 : (byte) 0;
        BinaryPrimitives.WriteInt32LittleEndian(buffer.AsSpan(2, 4), hostId);
        BinaryPrimitives.WriteInt32LittleEndian(buffer.AsSpan(6, 4), sessionId);
        BinaryPrimitives.WriteUInt16LittleEndian(buffer.AsSpan(10, 2), nameLength);
        BinaryPrimitives.WriteUInt32LittleEndian(buffer.AsSpan(12, 4), nameChecksum);

        return buffer;
    }

    public static SessionInfo DecodeInfo(ReadOnlySpan<byte> data) {
        if (data.Length != InfoLength)
            throw new InvalidDataException($"Unexpected session info length: {data.Length} (expected {InfoLength}).");

        if (data[0] != ProtocolVersion)
            throw new InvalidDataException($"Unsupported protocol version: {data[0]} (expected {ProtocolVersion}).");

        return new SessionInfo(
            HostId: BinaryPrimitives.ReadInt32LittleEndian(data.Slice(2, 4)),
            SessionId: BinaryPrimitives.ReadInt32LittleEndian(data.Slice(6, 4)),
            AlreadyJoined: (data[1] & 1) != 0,
            NameLength: BinaryPrimitives.ReadUInt16LittleEndian(data.Slice(10, 2)),
            NameChecksum: BinaryPrimitives.ReadUInt32LittleEndian(data.Slice(12, 4)));
    }

    // ───────────────────────────── Text helpers ─────────────────────────────

    /// <summary>
    /// UTF-8 encodes <paramref name="text"/> and, if needed, shortens it to at most <paramref name="maxBytes"/> bytes
    /// WITHOUT cutting a multi-byte character in half.
    /// </summary>
    public static byte[] EncodeText(string text, int maxBytes) {
        ArgumentNullException.ThrowIfNull(text);

        var bytes = Encoding.UTF8.GetBytes(text.Trim());

        if (bytes.Length <= maxBytes)
            return bytes;

        var cut = maxBytes;

        // Byte at index 'cut' is the first byte we would drop. If it is a continuation byte (10xxxxxx) we'd split a character.
        while (cut > 0 && (bytes[cut] & 0xC0) == 0x80)
            cut--;

        return bytes.AsSpan(0, cut).ToArray();
    }

    /// <summary>Strict decode: throws <see cref="InvalidDataException"/> instead of silently producing U+FFFD.</summary>
    public static string DecodeText(ReadOnlySpan<byte> data) {
        try {
            return StrictUtf8.GetString(data);
        }
        catch (DecoderFallbackException ex) {
            throw new InvalidDataException("The received text is not valid UTF-8.", ex);
        }
    }

    /// <summary>FNV-1a, 32 bit. Not cryptographic; it only has to detect truncated / duplicated / mixed-up data.</summary>
    public static uint Checksum(ReadOnlySpan<byte> data) {
        var hash = 2166136261u;

        foreach (var b in data) {
            hash ^= b;
            hash *= 16777619u;
        }

        return hash;
    }

    // ───────────────────────────── Chunks: [index][count][payload ≤ 18 bytes] ─────────────────────────────

    public static int ExpectedChunkCount(int totalBytes) => Math.Max(1, (totalBytes + ChunkPayloadLength - 1) / ChunkPayloadLength);

    public static byte[][] Chunk(ReadOnlySpan<byte> data) {
        var count = ExpectedChunkCount(data.Length);

        if (count > byte.MaxValue)
            throw new ArgumentException("Payload is too large to be chunked.", nameof(data));

        var chunks = new byte[count][];

        for (var i = 0; i < count; i++) {
            var offset = i * ChunkPayloadLength;
            var length = Math.Min(ChunkPayloadLength, data.Length - offset);
            var chunk = new byte[ChunkHeaderLength + Math.Max(length, 0)];

            chunk[0] = (byte) i;
            chunk[1] = (byte) count;

            if (length > 0)
                data.Slice(offset, length).CopyTo(chunk.AsSpan(ChunkHeaderLength));

            chunks[i] = chunk;
        }

        return chunks;
    }

    private static void ParseChunk(ReadOnlySpan<byte> chunk, out int index, out int count, out ReadOnlySpan<byte> payload) {
        if (chunk.Length < ChunkHeaderLength || chunk.Length > MaxAttPayload)
            throw new InvalidDataException($"Invalid chunk length: {chunk.Length}.");

        index = chunk[0];
        count = chunk[1];

        if (count == 0 || index >= count)
            throw new InvalidDataException($"Invalid chunk header: index {index}, count {count}.");

        payload = chunk[ChunkHeaderLength..];
    }

    /// <summary>
    /// Host side of the student-name write. Chunks must arrive in order (the client waits for the ATT response of every
    /// write before sending the next one). Chunk 0 always restarts the transfer, so an aborted earlier attempt can never
    /// leak into a new one. A repeat of the previous chunk (client retry) is ignored.
    /// </summary>
    public sealed class SequentialChunkAssembler(int maxTotalBytes) {
        private readonly List<byte> _buffer = [];
        private int _count = -1, _nextIndex;

        /// <summary>Returns the complete payload once the last chunk arrived, otherwise <c>null</c>.</summary>
        public byte[]? Add(ReadOnlySpan<byte> chunk) {
            ParseChunk(chunk, out var index, out var count, out var payload);

            if (index == 0) {
                _buffer.Clear();
                _count = count;
                _nextIndex = 0;
            }
            else if (count == _count && index == _nextIndex - 1) {
                return null; // duplicate of the previous chunk
            }
            else if (count != _count || index != _nextIndex) {
                Reset();
                throw new InvalidDataException($"Out-of-order chunk: got {index}/{count}, expected {_nextIndex}/{_count}.");
            }

            if (_buffer.Count + payload.Length > maxTotalBytes) {
                Reset();
                throw new InvalidDataException("The transfer exceeds the maximum allowed size.");
            }

            _buffer.AddRange(payload.ToArray());
            _nextIndex = index + 1;

            if (_nextIndex < _count)
                return null;

            var result = _buffer.ToArray();
            Reset();
            return result;
        }

        private void Reset() {
            _buffer.Clear();
            _count = -1;
            _nextIndex = 0;
        }
    }

    /// <summary>
    /// Client side of the session-name read. The host serves the chunks round-robin per client, so the client
    /// simply keeps reading until it has seen every index once; the order and the starting point do not matter.
    /// </summary>
    public sealed class UnorderedChunkCollector(int expectedCount) {
        private readonly byte[]?[] _parts = new byte[expectedCount][];
        private int _received;

        /// <summary>Returns <c>true</c> when every chunk has been received.</summary>
        public bool Add(ReadOnlySpan<byte> chunk) {
            ParseChunk(chunk, out var index, out var count, out var payload);

            if (count != _parts.Length)
                throw new InvalidDataException($"Chunk count mismatch: got {count}, expected {_parts.Length}.");

            if (_parts[index] is null) {
                _parts[index] = payload.ToArray();
                _received++;
            }

            return _received == _parts.Length;
        }

        public byte[] Assemble() {
            if (_received != _parts.Length)
                throw new InvalidOperationException("Not all chunks have been received.");

            return _parts.SelectMany(part => part!).ToArray();
        }
    }
}
