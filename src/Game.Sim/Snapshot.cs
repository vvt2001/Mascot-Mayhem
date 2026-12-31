using System;
using System.Collections.Generic;
using System.Linq.Expressions;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Threading.Tasks;

namespace Game.Sim;

/// <summary>
/// Turns a whole graph of objects into bytes and back, field by field, so that nothing a class keeps can be forgotten here.
/// Things both sides have anyway (the rules, the map) are handed over as "shared" and only their number is written.
/// The bytes fit only the build that wrote them: see MatchFile.Rules.
/// </summary>
public static class Snapshot
{
    private const byte Null = 0, New = 1, Known = 2, Shared = 3, Unused = 4;
    private const int Later = 8192;

    public static byte[] Write<T>(T root, IEnumerable<object> shared) where T : class
    {
        var w = new Writer();
        foreach (object o in shared) w.Shared.TryAdd(o, w.Shared.Count);
        Codec<T>.Write(w, root);
        return w.Done();
    }

    public static T Read<T>(byte[] bytes, IEnumerable<object> shared) where T : class
    {
        var r = new Reader(bytes);
        var once = new HashSet<object>(ReferenceEqualityComparer.Instance);
        foreach (object o in shared) if (once.Add(o)) r.Shared.Add(o);
        T root = Codec<T>.Read(r);
        if (!r.AtEnd) throw new InvalidOperationException("The snapshot is longer than what it describes");
        return root;
    }

    private sealed class Writer
    {
        public readonly Dictionary<object, int> Shared = new(ReferenceEqualityComparer.Instance), Known = new(ReferenceEqualityComparer.Instance);
        private byte[] _to = new byte[1 << 20];
        private int _n;

        public Span<byte> Room(int bytes)
        {
            if (_n + bytes > _to.Length) Array.Resize(ref _to, Math.Max(_to.Length * 2, _n + bytes));
            return _to.AsSpan(_n, bytes);
        }

        public void Took(int bytes) => _n += bytes;
        public void Raw<T>(T v) where T : struct { int n = Unsafe.SizeOf<T>(); Unsafe.WriteUnaligned(ref Room(n)[0], v); _n += n; }
        public void Bytes(ReadOnlySpan<byte> v) { v.CopyTo(Room(v.Length)); _n += v.Length; }

        private readonly List<(int At, int[] Data)> _big = [];
        /// <summary>Big arrays wait until the end, when all processors help: the game stands still meanwhile.</summary>
        public void Put(int[] data) => _big.Add((_n, data));

        public byte[] Done()
        {
            var squeezed = new byte[_big.Count][];
            Parallel.For(0, _big.Count, i =>
            {
                byte[] room = System.Buffers.ArrayPool<byte>.Shared.Rent(_big[i].Data.Length * 5);
                squeezed[i] = room.AsSpan(0, Squeeze(_big[i].Data, room)).ToArray();
                System.Buffers.ArrayPool<byte>.Shared.Return(room);
            });
            long all = _n;
            foreach (byte[] b in squeezed) all += b.Length;
            var done = new byte[all];
            int from = 0, to = 0;
            for (int i = 0; i <= _big.Count; i++)
            {
                int until = i < _big.Count ? _big[i].At : _n;
                _to.AsSpan(from, until - from).CopyTo(done.AsSpan(to));
                to += until - from;
                from = until;
                if (i == _big.Count) break;
                squeezed[i].CopyTo(done, to);
                to += squeezed[i].Length;
            }
            return done;
        }
    }

    private sealed class Reader(byte[] from)
    {
        public readonly List<object> Shared = [], Known = [];
        private int _n;
        public bool AtEnd => _n == from.Length;
        public ReadOnlySpan<byte> Rest => from.AsSpan(_n);
        public void Took(int bytes) => _n += bytes;
        public T Raw<T>() where T : struct { T v = MemoryMarshal.Read<T>(from.AsSpan(_n)); _n += Unsafe.SizeOf<T>(); return v; }
        public ReadOnlySpan<byte> Bytes(int n) { ReadOnlySpan<byte> v = from.AsSpan(_n, n); _n += n; return v; }
    }

    /// <summary>How to write and read one type. Built once, from its fields.</summary>
    private static class Codec<T>
    {
        public static readonly Action<Writer, T> Write;
        public static readonly Func<Reader, T> Read;

        static Codec()
        {
            Type t = typeof(T);
            if (!RuntimeHelpers.IsReferenceOrContainsReferences<T>()) (Write, Read) = Pair("Plain", t);
            else if (t.IsArray && t.GetArrayRank() == 1) (Write, Read) = Pair("Array", t.GetElementType()!);
            else if (t.IsGenericType && t.GetGenericTypeDefinition() == typeof(List<>)) (Write, Read) = Pair("List", t.GetGenericArguments()[0]);
            else if (t.IsValueType) (Write, Read) = (WriteFields(), ReadStruct());
            else if (t.IsSealed && t != typeof(string) && !typeof(Delegate).IsAssignableFrom(t)) (Write, Read) = (WriteObject(WriteFields()), ReadObject(FillFields()));
            else throw new NotSupportedException($"A snapshot cannot hold a {t}");
        }

        private static (Action<Writer, T>, Func<Reader, T>) Pair(string kind, Type element)
        {
            MethodInfo Find(string name) => typeof(Snapshot).GetMethod(name, BindingFlags.NonPublic | BindingFlags.Static)!.MakeGenericMethod(element);
            return (Find($"Write{kind}").CreateDelegate<Action<Writer, T>>(), Find($"Read{kind}").CreateDelegate<Func<Reader, T>>());
        }

        private static FieldInfo[] Fields()
        {
            FieldInfo[] all = typeof(T).GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            Array.Sort(all, (a, b) => a.MetadataToken.CompareTo(b.MetadataToken));
            return all;
        }

        private static Action<Writer, T> WriteFields()
        {
            ParameterExpression w = Expression.Parameter(typeof(Writer)), v = Expression.Parameter(typeof(T));
            var all = new List<Expression> { Expression.Empty() };
            foreach (FieldInfo f in Fields()) all.Add(Expression.Invoke(Expression.Field(null, typeof(Codec<>).MakeGenericType(f.FieldType), "Write"), w, Expression.Field(v, f)));
            return Expression.Lambda<Action<Writer, T>>(Expression.Block(all), w, v).Compile();
        }

        private static Expression Fill(Expression r, ParameterExpression v)
        {
            var all = new List<Expression> { Expression.Empty() };
            foreach (FieldInfo f in Fields())
            {
                Expression value = Expression.Invoke(Expression.Field(null, typeof(Codec<>).MakeGenericType(f.FieldType), "Read"), r);
                // Only reflection may write to a readonly field.
                all.Add(f.IsInitOnly ? Expression.Call(Expression.Constant(f), typeof(FieldInfo).GetMethod("SetValue", [typeof(object), typeof(object)])!, Expression.Convert(v, typeof(object)), Expression.Convert(value, typeof(object)))
                    : Expression.Assign(Expression.Field(v, f), value));
            }
            return Expression.Block(all);
        }

        private static Action<Reader, T> FillFields()
        {
            ParameterExpression r = Expression.Parameter(typeof(Reader)), v = Expression.Parameter(typeof(T));
            return Expression.Lambda<Action<Reader, T>>(Fill(r, v), r, v).Compile();
        }

        private static Func<Reader, T> ReadStruct()
        {
            if (Array.Exists(Fields(), f => f.IsInitOnly)) throw new NotSupportedException($"{typeof(T)} mixes references with readonly fields");
            ParameterExpression r = Expression.Parameter(typeof(Reader)), v = Expression.Variable(typeof(T));
            return Expression.Lambda<Func<Reader, T>>(Expression.Block([v], Expression.Assign(v, Expression.Default(typeof(T))), Fill(r, v), v), r).Compile();
        }

        private static Action<Writer, T> WriteObject(Action<Writer, T> fields) => (w, v) =>
        {
            // Most places for entities were never used, and there are thousands of them.
            if (v is Entity { Def: null }) { w.Raw(Unused); return; }
            if (Begin(w, v)) fields(w, v);
        };

        private static Func<Reader, T> ReadObject(Action<Reader, T> fill) => r =>
        {
            byte what = r.Raw<byte>();
            if (what == Unused) return (T)(object)new Entity();
            if (what != New) return (T)Old(r, what)!;
            var v = (T)RuntimeHelpers.GetUninitializedObject(typeof(T));
            r.Known.Add(v!);
            fill(r, v);
            return v;
        };
    }

    /// <summary>True if the contents have to follow, because this one is met for the first time.</summary>
    private static bool Begin(Writer w, object? v)
    {
        if (v == null) { w.Raw(Null); return false; }
        if (w.Shared.TryGetValue(v, out int i)) { w.Raw(Shared); w.Raw(i); return false; }
        if (w.Known.TryGetValue(v, out i)) { w.Raw(Known); w.Raw(i); return false; }
        w.Known.Add(v, w.Known.Count);
        w.Raw(New);
        return true;
    }

    private static object? Old(Reader r, byte what) => what switch
    {
        Null => null, Known => r.Known[r.Raw<int>()], Shared => r.Shared[r.Raw<int>()], _ => throw new InvalidOperationException("The snapshot is damaged"),
    };

    private static void WritePlain<E>(Writer w, E v) where E : struct => w.Raw(v);
    private static E ReadPlain<E>(Reader r) where E : struct => r.Raw<E>();

    private static void WriteArray<E>(Writer w, E[]? v)
    {
        if (!Begin(w, v)) return;
        w.Raw(v!.Length);
        if (v is int[] { Length: >= Later } big && typeof(E) == typeof(int)) w.Put(big);
        else WriteAll<E>(w, v);
    }

    private static E[]? ReadArray<E>(Reader r)
    {
        byte what = r.Raw<byte>();
        if (what != New) return (E[]?)Old(r, what);
        var v = new E[r.Raw<int>()];
        r.Known.Add(v);
        ReadAll<E>(r, v);
        return v;
    }

    private static void WriteList<E>(Writer w, List<E>? v)
    {
        if (!Begin(w, v)) return;
        w.Raw(v!.Count);
        WriteAll<E>(w, CollectionsMarshal.AsSpan(v));
    }

    private static List<E>? ReadList<E>(Reader r)
    {
        byte what = r.Raw<byte>();
        if (what != New) return (List<E>?)Old(r, what);
        int n = r.Raw<int>();
        var v = new List<E>(n);
        r.Known.Add(v);
        CollectionsMarshal.SetCount(v, n);
        ReadAll<E>(r, CollectionsMarshal.AsSpan(v));
        return v;
    }

    private static void WriteAll<E>(Writer w, ReadOnlySpan<E> v)
    {
        if (typeof(E) == typeof(int)) { ReadOnlySpan<int> ints = MemoryMarshal.Cast<byte, int>(Raw(v)); w.Took(Squeeze(ints, w.Room(ints.Length * 5))); }
        else if (!RuntimeHelpers.IsReferenceOrContainsReferences<E>()) w.Bytes(Raw(v));
        else foreach (E e in v) Codec<E>.Write(w, e);
    }

    private static void ReadAll<E>(Reader r, Span<E> v)
    {
        if (typeof(E) == typeof(int)) ReadInts(r, MemoryMarshal.Cast<byte, int>(Raw(v)));
        else if (!RuntimeHelpers.IsReferenceOrContainsReferences<E>()) { Span<byte> to = Raw(v); r.Bytes(to.Length).CopyTo(to); }
        else for (int i = 0; i < v.Length; i++) v[i] = Codec<E>.Read(r);
    }

    private static Span<byte> Raw<E>(ReadOnlySpan<E> v) => v.IsEmpty ? [] : MemoryMarshal.CreateSpan(ref Unsafe.As<E, byte>(ref MemoryMarshal.GetReference(v)), v.Length * Unsafe.SizeOf<E>());

    /// <summary>Only the difference to the number before, in as few bytes as it takes. The distance maps, by far the biggest part, shrink to a third.</summary>
    private static int Squeeze(ReadOnlySpan<int> v, Span<byte> to)
    {
        int n = 0, last = 0;
        foreach (int x in v)
        {
            int d = unchecked(x - last);
            uint u = unchecked((uint)(d << 1 ^ d >> 31));
            for (; u >= 128; u >>= 7) to[n++] = (byte)(u | 128);
            to[n++] = (byte)u;
            last = x;
        }
        return n;
    }

    private static void ReadInts(Reader r, Span<int> v)
    {
        ReadOnlySpan<byte> from = r.Rest;
        int n = 0, last = 0;
        for (int i = 0; i < v.Length; i++)
        {
            uint u = 0;
            for (int shift = 0; ; shift += 7) { byte b = from[n++]; u |= (uint)(b & 127) << shift; if (b < 128) break; }
            v[i] = last = unchecked(last + ((int)(u >> 1) ^ -(int)(u & 1)));
        }
        r.Took(n);
    }
}
