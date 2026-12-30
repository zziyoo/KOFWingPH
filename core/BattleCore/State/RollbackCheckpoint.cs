using System.Buffers;
using System.Buffers.Binary;
using System.Linq.Expressions;
using System.Reflection;
using System.Security.Cryptography;

namespace NewKOF.BattleCore.State;

/// <summary>
/// A round-local restore point immediately before State.Frame. BattleState and
/// its descendants are immutable. Restoring is a reference assignment, followed
/// by Step with the original simulation configuration and the corrected inputs.
/// Never deserialize a checkpoint from a peer.
/// </summary>
public readonly record struct RollbackCheckpoint(BattleState State)
{
    // Bump for changes to the field layout or its canonical encoding.
    public const int ProtocolVersion = 2;

    public ulong ComputeHash() => ComputeHash(State);

    /// <summary>Diagnostic checksum, not a message authenticator.</summary>
    public static ulong ComputeHash(BattleState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        using var buffer = new HashBuffer();
        buffer.Word(ProtocolVersion);
        // Only non-default reflection metadata extends the v2 stream. Records
        // are fixed-width and keyed by the same unique ID as the legacy body.
        // PRJ1, SEG1 and the root presence word (1) are distinct.
        var shots = state.Projectiles;
        for (int i = 0; i < shots.Count; i++)
        {
            var shot = shots[i];
            if (!shot.ReflectionDamageUnits.HasValue && !shot.IsUnscaledEntitySample) continue;
            buffer.Word(0x314A5250UL); // PRJ1, little endian
            buffer.Word((ulong)shot.ProjectileId);
            buffer.Word(shot.ReflectionDamageUnits.HasValue ? 1UL : 0UL);
            buffer.Word((ulong)shot.ReflectionDamageUnits.GetValueOrDefault());
            buffer.Word(shot.IsUnscaledEntitySample ? 1UL : 0UL);
        }
        // L8's unsegmented v2 stream begins with the non-null BattleState
        // marker (1). Only segmented states carry this disjoint extension.
        // BattleState reserves zero for an absent seat, never a spent mask.
        var p1 = state.Fighter(0).SettledContactSegments;
        var p2 = state.Fighter(1).SettledContactSegments;
        if (p1.HasValue || p2.HasValue)
        {
            buffer.Word(0x31474553UL); // SEG1, little endian
            buffer.Word(p1.GetValueOrDefault());
            buffer.Word(p2.GetValueOrDefault());
        }
        WriteState(buffer, state);
        return buffer.Finish();
    }

    // Build a typed visitor once, exclusively from local Core types. Public
    // properties alone omit the private recognition edges, reservation flags
    // and BufferedResult clocks. Never hash object identity, CLR padding,
    // GetHashCode(), the process culture or reflection enumeration order.
    private static readonly Action<HashBuffer, BattleState> WriteState =
        (Action<HashBuffer, BattleState>)CompileWriter(typeof(BattleState));

    private static Delegate CompileWriter(Type type)
    {
        var buffer = Expression.Parameter(typeof(HashBuffer));
        var value = Expression.Parameter(type);
        return Expression.Lambda(Visit(buffer, value), buffer, value).Compile();
    }

    private static Expression Visit(ParameterExpression buffer, Expression value)
    {
        Type type = value.Type;
        Expression Word(Expression number) =>
            Expression.Call(buffer, nameof(HashBuffer.Word), null, number);
        Expression Optional(Expression present, Expression body) =>
            Expression.IfThenElse(present, Expression.Block(Word(Expression.Constant(1UL)), body),
                Word(Expression.Constant(0UL)));

        if (type == typeof(bool))
            return Word(Expression.Condition(value, Expression.Constant(1UL), Expression.Constant(0UL)));
        if (type.IsEnum || type == typeof(int) || type == typeof(long) || type == typeof(uint)
            || type == typeof(ushort) || type == typeof(ulong))
            return Word(Expression.Convert(value, typeof(ulong)));
        if (type == typeof(float))
            return Word(Expression.Convert(Expression.Call(typeof(BitConverter),
                nameof(BitConverter.SingleToUInt32Bits), null, value), typeof(ulong)));
        if (type == typeof(decimal))
            return Expression.Call(buffer, nameof(HashBuffer.DecimalBits), null, value);
        if (Nullable.GetUnderlyingType(type) is not null)
            return Optional(Expression.Property(value, "HasValue"), Visit(buffer, Expression.Property(value, "Value")));

        Expression contents;
        if (type == typeof(string))
            contents = Expression.Call(buffer, nameof(HashBuffer.Text), null, value);
        else if (type == typeof(Func<string, bool>) || type == typeof(Simulation.RootThrowRound)
            || type == typeof(Simulation.NormalThrowRound) || type == typeof(Simulation.ImportedThrowRound))
            // Step delegates and linked source programs (including references back to
            // BattleState) cannot enter a Terry room. Encode null, reject actual values.
            contents = Expression.Throw(Expression.New(typeof(NotSupportedException)
                .GetConstructor([typeof(string)])!, Expression.Constant($"Not a room snapshot: {type}")));
        else if (type == typeof(IReadOnlyDictionary<string, int>))
            contents = Expression.Call(buffer, nameof(HashBuffer.Variables), null, value);
        else if (type.IsSZArray || type.IsGenericType && type.GetGenericTypeDefinition() == typeof(IReadOnlyList<>))
        {
            Type item = type.GetElementType() ?? type.GetGenericArguments()[0];
            contents = Expression.Call(buffer, nameof(HashBuffer.Items), [item], value,
                Expression.Constant(CompileWriter(item)));
        }
        else
        {
            if (type.Assembly != typeof(BattleState).Assembly || !type.IsSealed ||
                (!type.IsValueType && type.BaseType != typeof(object)))
                throw new NotSupportedException($"Unsupported checkpoint type: {type}");

            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
            var fields = type.GetFields(flags).ToList();
            // These exact fields are emitted in the prefix above. Require a
            // unique match so that layout drift cannot silently drop state.
            void PrefixField(string property, Type fieldType) =>
                fields.Remove(fields.Single(f => f.Name == $"<{property}>k__BackingField" && f.FieldType == fieldType));
            if (type == typeof(FighterState))
                PrefixField(nameof(FighterState.SettledContactSegments), typeof(uint?));
            if (type == typeof(ProjectileState))
            {
                PrefixField(nameof(ProjectileState.ReflectionDamageUnits), typeof(int?));
                PrefixField(nameof(ProjectileState.IsUnscaledEntitySample), typeof(bool));
            }
            contents = Expression.Block(fields.OrderBy(f => f.Name, StringComparer.Ordinal)
                .Select(f => Visit(buffer, Expression.Field(value, f))));
        }
        return type.IsValueType ? contents :
            Optional(Expression.ReferenceNotEqual(value, Expression.Constant(null, type)), contents);
    }

    private sealed class HashBuffer : IDisposable
    {
        private byte[] _bytes = ArrayPool<byte>.Shared.Rent(8192);
        private int _length;

        public void Word(ulong value)
        {
            if (_length > _bytes.Length - sizeof(ulong))
            {
                var larger = ArrayPool<byte>.Shared.Rent(checked(_length * 2));
                _bytes.CopyTo(larger, 0);
                ArrayPool<byte>.Shared.Return(_bytes);
                _bytes = larger;
            }
            BinaryPrimitives.WriteUInt64LittleEndian(_bytes.AsSpan(_length), value);
            _length += sizeof(ulong);
        }

        public void Text(string text)
        {
            Word((ulong)text.Length);
            foreach (char unit in text)
                Word(unit);
        }

        public void DecimalBits(decimal value)
        {
            Span<int> bits = stackalloc int[4];
            decimal.GetBits(value, bits);
            foreach (int part in bits) Word(unchecked((uint)part));
        }

        public void Variables(IReadOnlyDictionary<string, int> values)
        {
            Word((ulong)values.Count);
            foreach (var pair in values.OrderBy(x => x.Key, StringComparer.Ordinal))
            {
                Text(pair.Key);
                Word(unchecked((ulong)pair.Value));
            }
        }

        public void Items<T>(IReadOnlyList<T> items, Action<HashBuffer, T> write)
        {
            Word((ulong)items.Count);
            for (int i = 0; i < items.Count; i++)
                write(this, items[i]);
        }

        public ulong Finish()
        {
            Span<byte> digest = stackalloc byte[SHA256.HashSizeInBytes];
            SHA256.HashData(_bytes.AsSpan(0, _length), digest);
            return BinaryPrimitives.ReadUInt64LittleEndian(digest);
        }

        public void Dispose() => ArrayPool<byte>.Shared.Return(_bytes);
    }
}
