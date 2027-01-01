using System.Buffers.Binary;
using Godot;

namespace NewKOF.Game;

/// <summary>Decode only known data formats. pack:// keys never reach Godot's ResourceLoader.</summary>
internal sealed class PackAssets(PackFiles files, PackBudget budget) : IDisposable
{
    private const int MiB = 1024 * 1024;
    internal readonly Dictionary<string, Texture2D> Textures = new(StringComparer.Ordinal);
    internal readonly Dictionary<string, AudioStream> Streams = new(StringComparer.Ordinal);

    internal string Texture(string name)
    {
        if (!name.EndsWith(".png", StringComparison.Ordinal)) throw new InvalidDataException("Expected PNG");
        string key = files.Key(name);
        if (Textures.ContainsKey(key)) return key;
        byte[] bytes = files.Bytes(name, 32 * MiB);
        if (bytes.Length < 45 || bytes[0] != 0x89 || !bytes.AsSpan(1, 7).SequenceEqual("PNG\r\n\u001a\n"u8) ||
            !bytes.AsSpan(12, 4).SequenceEqual("IHDR"u8))
            throw new InvalidDataException($"Invalid PNG: {name}");
        int width = BinaryPrimitives.ReadInt32BigEndian(bytes.AsSpan(16));
        int height = BinaryPrimitives.ReadInt32BigEndian(bytes.AsSpan(20));
        if (width is < 1 or > 8192 || height is < 1 or > 8192 || width * height > 16 * MiB)
            throw new InvalidDataException($"PNG dimensions out of range: {name}");
        budget.ChargePixels(width * height);
        using var image = new Image();
        if (image.LoadPngFromBuffer(bytes) != Error.Ok || image.GetWidth() != width || image.GetHeight() != height)
            throw new InvalidDataException($"Cannot decode PNG: {name}");
        Textures.Add(key, ImageTexture.CreateFromImage(image) ?? throw new InvalidDataException("PNG upload failed"));
        return key;
    }

    internal string Audio(string name, bool sample = false)
    {
        bool wav = name.EndsWith(".wav", StringComparison.Ordinal);
        if (!wav && (sample || !name.EndsWith(".mp3", StringComparison.Ordinal)))
            throw new InvalidDataException($"Unsupported audio: {name}");
        string key = files.Key(name);
        if (!Streams.TryGetValue(key, out var stream))
        {
            byte[] bytes = files.Bytes(name, sample ? 8 * MiB : 64 * MiB);
            stream = wav ? Pcm(bytes) : Mp3(bytes);
            if (stream is null) throw new InvalidDataException($"Cannot decode audio: {name}");
            Streams.Add(key, stream);
        }
        double length = stream.GetLength();
        if (!double.IsFinite(length) || length <= 0 || length > (sample ? 30 : 1200))
            throw new InvalidDataException($"Invalid audio duration: {name}");
        return key;
    }

    private static AudioStreamMP3? Mp3(byte[] bytes)
    {
        // Do not send arbitrary data to the decoder. Accept a bounded ID3v2 tag and
        // an MPEG-1/2/2.5 Layer III frame header. Godot still has to decode the stream.
        ReadOnlySpan<byte> data = bytes;
        if (data.StartsWith("ID3"u8))
        {
            if (data.Length < 10 || data[3] is < 2 or > 4) throw new InvalidDataException("Invalid ID3 header");
            int length = 0;
            foreach (byte b in data[6..10])
            {
                if (b >= 128) throw new InvalidDataException("Invalid ID3 size");
                length = (length << 7) | b;
            }
            int start = 10 + length + (data[3] == 4 && (data[5] & 16) != 0 ? 10 : 0);
            if (start >= data.Length) throw new InvalidDataException("Truncated MP3");
            data = data[start..];
        }
        if (data.Length < 24 || data[0] != 255 || (data[1] & 0xe6) != 0xe2 ||
            (data[1] & 0x18) == 0x08 || (data[2] >> 4) is 0 or 15 || (data[2] & 12) == 12)
            throw new InvalidDataException("Expected an MP3 frame");
        return AudioStreamMP3.LoadFromBuffer(bytes);
    }

    // PCM only. Verify chunk extents and rate before handing raw samples to Godot.
    private static AudioStreamWav Pcm(ReadOnlySpan<byte> data)
    {
        if (data.Length < 44 || !data[..4].SequenceEqual("RIFF"u8) || !data[8..12].SequenceEqual("WAVE"u8) ||
            BinaryPrimitives.ReadUInt32LittleEndian(data[4..]) != data.Length - 8)
            throw new InvalidDataException("Invalid WAV header");
        ReadOnlySpan<byte> format = default, samples = default;
        for (int i = 12; i < data.Length;)
        {
            if (data.Length - i < 8) throw new InvalidDataException("Truncated WAV chunk");
            int size = BinaryPrimitives.ReadInt32LittleEndian(data[(i + 4)..]);
            if (size < 0 || size + (long)(size & 1) > data.Length - i - 8)
                throw new InvalidDataException("Invalid WAV chunk size");
            var tag = data.Slice(i, 4);
            if (tag.SequenceEqual("fmt "u8))
            {
                if (!format.IsEmpty || size < 16) throw new InvalidDataException("Invalid WAV format");
                format = data.Slice(i + 8, size);
            }
            else if (tag.SequenceEqual("data"u8))
            {
                if (!samples.IsEmpty || size == 0) throw new InvalidDataException("Invalid WAV samples");
                samples = data.Slice(i + 8, size);
            }
            i += 8 + size + (size & 1);
        }
        if (format.IsEmpty || samples.IsEmpty || BinaryPrimitives.ReadUInt16LittleEndian(format) != 1)
            throw new InvalidDataException("Expected PCM WAV");
        int channels = BinaryPrimitives.ReadUInt16LittleEndian(format[2..]);
        int rate = BinaryPrimitives.ReadInt32LittleEndian(format[4..]);
        int bits = BinaryPrimitives.ReadUInt16LittleEndian(format[14..]);
        int stride = channels * bits / 8;
        if (channels is not (1 or 2) || bits != 16 || rate is < 8000 or > 96000 ||
            BinaryPrimitives.ReadUInt16LittleEndian(format[12..]) != stride ||
            BinaryPrimitives.ReadInt32LittleEndian(format[8..]) != rate * stride || samples.Length % stride != 0)
            throw new InvalidDataException("Expected 16-bit PCM WAV with 1–2 channels at 8000–96000 Hz");
        return new AudioStreamWav
        {
            Format = AudioStreamWav.FormatEnum.Format16Bits, Stereo = channels == 2,
            MixRate = rate, Data = samples.ToArray(),
        };
    }

    public void Dispose()
    {
        foreach (var texture in Textures.Values) texture.Dispose();
        foreach (var stream in Streams.Values) stream.Dispose();
        Textures.Clear();
        Streams.Clear();
    }
}
