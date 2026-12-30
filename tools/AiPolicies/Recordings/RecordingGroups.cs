using System.Buffers.Binary;
using System.Text;
using NewKOF.AiExchange;
using NewKOF.BattleCore.Input;

namespace NewKOF.AiPolicies;

// Conservative leakage guard. A whole file is a node. An exact shared battle
// round or non-idle seat binds two nodes, even across roles, RNGs or intro lengths.
internal sealed class RecordingGroups
{
    private readonly Dictionary<string, string> _parent = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _owners = new(StringComparer.Ordinal);

    internal string Root(string sha)
    {
        if (!_parent.TryGetValue(sha, out var parent))
            throw new InvalidDataException("Related recording is absent.");
        return parent == sha ? sha : _parent[sha] = Root(parent);
    }

    internal void Join(string left, string right)
    {
        string a = Root(left), b = Root(right);
        if (a != b) _parent[b] = a;
    }

    internal void Add(string sha, RecordingReport report, RecordingSample[] rows)
    {
        _parent.Add(sha, sha);
        void Bind(string key)
        {
            if (!_owners.TryAdd(key, sha)) Join(sha, _owners[key]);
        }

        int offset = 0;
        foreach (var round in report.Rounds)
        {
            foreach (bool effective in new[] { false, true })
            {
                string Lane(int seat)
                {
                    var plain = new byte[round.Frames * 2];
                    var flipped = new byte[plain.Length];
                    bool active = false;
                    for (int i = 0; i < round.Frames; i++)
                    {
                        var row = rows[offset + 2 * i + seat];
                        var bits = effective ? row.Effective : row.Submitted;
                        active |= bits != InputBits.None;
                        BinaryPrimitives.WriteUInt16LittleEndian(plain.AsSpan(2 * i), (ushort)bits);
                        const InputBits horizontal = InputBits.Left | InputBits.Right;
                        if ((bits & horizontal) is InputBits.Left or InputBits.Right) bits ^= horizontal;
                        BinaryPrimitives.WriteUInt16LittleEndian(flipped.AsSpan(2 * i), (ushort)bits);
                    }
                    // Choose one orientation for the entire sequence, never frame by frame.
                    string key = Wire.Hash(plain.AsSpan().SequenceCompareTo(flipped) <= 0 ? plain : flipped);
                    if (active) Bind("seat:" + key);
                    return key;
                }
                string first = Lane(0), second = Lane(1);
                if (string.CompareOrdinal(first, second) > 0) (first, second) = (second, first);
                Bind("pair:" + first + second);
            }
            offset += round.Frames * 2;
        }
        if (offset != rows.Length) throw new InvalidDataException("Missing seat steps.");
    }

    internal static string GroupHash(IEnumerable<string> sortedMembers) =>
        Wire.Hash(Encoding.ASCII.GetBytes("NKMR/group/v1\n" + string.Join('\n', sortedMembers)));

    internal static DatasetSplit Assign(uint seed, string group)
    {
        Span<byte> bytes = stackalloc byte[36];
        BinaryPrimitives.WriteUInt32BigEndian(bytes, seed);
        Convert.FromHexString(group).CopyTo(bytes[4..]);
        byte[] hash = System.Security.Cryptography.SHA256.HashData(bytes);
        uint bucket = BinaryPrimitives.ReadUInt32BigEndian(hash) % 10;
        return bucket switch { 8 => DatasetSplit.Validation, 9 => DatasetSplit.Test, _ => DatasetSplit.Train };
    }
}
