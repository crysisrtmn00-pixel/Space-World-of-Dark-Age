// Stores of IL2CPP references with the GC's write barrier (crash review 2026-12-13).
// Why: the client runs Unity's incremental GC (DarkOrbit_Data/boot.config gc-max-time-slice=3: Boehm with manually marked dirty pages; the
// client's own compiled code calls its write barrier after every reference store, 111,638 call sites in GameAssembly.dll 1.1.120). A
// pointer stored into an IL2CPP heap object has to go through il2cpp_gc_wbarrier_set_field (1.1.120: *slot = value, then GC_dirty(slot)
// while the GC is incremental); otherwise a collection that already scanned the object never sees the new value. The value (a string just
// made by IL2CPP.ManagedStringToIl2Cpp has no other holder) is then freed when that cycle ends and the slot keeps a dangling pointer; a
// freed object's first word becomes the free list's link, so the client's next use reads garbage as its klass. A freed string used as a
// key looks exactly like the crash of 2026-11-14 and 2026-12-12 (Dictionary<ref, ...>.FindEntry reading key->klass of a freed key).
// Il2CppInterop 1.5.3 stores without the barrier (checked in its IL on 2026-12-13):
//   - Il2CppStringArray.set_Item and Il2CppReferenceArray<T>.set_Item (StoreValue), so also their (T[]) constructors and the implicit
//     string[] / T[] conversions, which fill the new array through set_Item;
//   - every generated setter of a reference-type instance field (BuildPart.LootID = ..., MapsConfigPattern.Name = ...): the generated code
//     calls IL2CPP.FieldWriteWbarrierStub, which is a plain store in 1.5.3, and nothing replaces it at run time.
// Not needed for value-type arrays and fields (bytes, ints, floats, Vector3, Color32: no GC pointers), static fields (their setters go
// through il2cpp_field_static_set_value, libil2cpp's own store) and IL2CPP methods (List.Add, TMP_Text.text ...: barriers of their own).
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.InteropServices;
using Il2CppInterop.Runtime;
using Il2CppInterop.Runtime.InteropTypes;
using Il2CppInterop.Runtime.InteropTypes.Arrays;

namespace OpenOrbit;

static class GcSafe
{
    internal static BepInEx.Logging.ManualLogSource Log;

    // libil2cpp's own answers (GameAssembly.dll 1.1.120 exports both; Il2CppInterop 1.5.3 does not wrap them)
    [DllImport("GameAssembly", CallingConvention = CallingConvention.Cdecl)]
    static extern int il2cpp_array_object_header_size();

    [DllImport("GameAssembly", CallingConvention = CallingConvention.Cdecl)]
    [return: MarshalAs(UnmanagedType.I1)]
    static extern bool il2cpp_gc_is_incremental();

    const int FIELD_ATTRIBUTE_STATIC = 0x10;
    static readonly object gate = new();
    static int first = -1;                  // bytes from an array's pointer to its item 0 (16 on this 32-bit client); 0: plain stores only
    static string firstSaid = "array layout not looked up yet";
    static readonly Dictionary<(Type, string), int> offsets = new();    // (wrapper type, property) -> the field's offset; 0: plain store
    static int items, fields, plain;        // barrier stores into array items / fields; stores left to Il2CppInterop's plain store

    // ------------------------------------------------------------ arrays

    // a[i] = s on an IL2CPP string array (the client's own string[] in a Harmony patch, or one made by NewStrings)
    internal static void SetItem(Il2CppStringArray a, int i, string s)
    {
        if (a == null)
            throw new ArgumentNullException(nameof(a));
        if ((uint)i >= (uint)a.Length)
            throw new ArgumentOutOfRangeException(nameof(i), "Array index may not be negative or above length of the array");
        int h = First();
        if (h <= 0)
        {
            a[i] = s;
            plain++;
            return;
        }
        IntPtr arr = a.Pointer;
        IL2CPP.il2cpp_gc_wbarrier_set_field(arr, IntPtr.Add(arr, h + i * IntPtr.Size), IL2CPP.ManagedStringToIl2Cpp(s));
        GC.KeepAlive(a);
        items++;
    }

    // a[i] = v on an IL2CPP array of references (an array of IL2CPP value types holds them inline: Il2CppInterop's own store stays)
    internal static void SetItem<T>(Il2CppReferenceArray<T> a, int i, T v) where T : Il2CppObjectBase
    {
        if (a == null)
            throw new ArgumentNullException(nameof(a));
        if ((uint)i >= (uint)a.Length)
            throw new ArgumentOutOfRangeException(nameof(i), "Array index may not be negative or above length of the array");
        int h = First();
        IntPtr klass = Il2CppClassPointerStore<T>.NativeClassPtr;
        if (h <= 0 || klass == IntPtr.Zero || IL2CPP.il2cpp_class_is_valuetype(klass))
        {
            a[i] = v;
            plain++;
            return;
        }
        IntPtr arr = a.Pointer;
        IL2CPP.il2cpp_gc_wbarrier_set_field(arr, IntPtr.Add(arr, h + i * IntPtr.Size), IL2CPP.Il2CppObjectBaseToPtr(v));
        GC.KeepAlive(a);
        GC.KeepAlive(v);
        items++;
    }

    // a new IL2CPP string array holding these strings: instead of new Il2CppStringArray(string[]) or an implicit string[] conversion
    // (an IL2CPP method's string[] parameter given a C# string[]), which fill it without the barrier
    internal static Il2CppStringArray NewStrings(params string[] s)
    {
        var a = new Il2CppStringArray(s.Length);
        for (int i = 0; i < s.Length; i++)
            if (s[i] != null)
                SetItem(a, i, s[i]);
        return a;
    }

    // where item 0 of an IL2CPP array starts: libil2cpp's array header size, accepted only where Il2CppInterop's own indexer puts the items
    // too (its Il2CppArrayBase.ArrayStartPointer is not public): eight bytes written through it are read back at that offset; then one
    // string stored with the barrier has to read back through Il2CppInterop's own reader. 0 (no barrier stores at all, fields included):
    // Il2CppInterop's plain stores, the behaviour before 2026-12-13
    static int First()
    {
        if (first >= 0)
            return first;
        lock (gate)
        {
            if (first >= 0)
                return first;
            int h, ok = 0;
            string from;
            try
            {
                h = il2cpp_array_object_header_size();
                from = "libil2cpp's header size";
            }
            catch (Exception)
            {
                h = Marshal.SizeOf<Il2CppInterop.Runtime.Runtime.Il2CppObject>() + 2 * IntPtr.Size;   // a GameAssembly without the export:
                from = "Il2CppInterop's header sum";                                              // object, bounds, max_length
            }
            try
            {
                var probe = new Il2CppStructArray<byte>(8);
                for (int k = 0; k < 8; k++)
                    probe[k] = (byte)(0xA5 + k);
                IntPtr p = probe.Pointer;
                bool same = h >= 2 * IntPtr.Size && h <= 64 && h % IntPtr.Size == 0;
                for (int k = 0; same && k < 8; k++)
                    same = Marshal.ReadByte(p, h + k) == (byte)(0xA5 + k);
                GC.KeepAlive(probe);
                ok = same ? h : 0;
                firstSaid = same ? $"array items at +{h} ({from}, where Il2CppInterop puts them too)"
                                 : $"array items not at +{h} ({from}): Il2CppInterop's plain stores are used";
            }
            catch (Exception e)
            {
                firstSaid = $"array layout not checked ({e.Message}): Il2CppInterop's plain stores are used";
            }
            if (ok > 0)
            {
                try
                {
                    const string PROBE = "gc-safe probe";
                    var t = new Il2CppStringArray(1);
                    IntPtr ta = t.Pointer;
                    IL2CPP.il2cpp_gc_wbarrier_set_field(ta, IntPtr.Add(ta, ok), IL2CPP.ManagedStringToIl2Cpp(PROBE));
                    if (t[0] != PROBE)
                    {
                        ok = 0;
                        firstSaid = $"a barrier store at +{h} did not read back: Il2CppInterop's plain stores are used";
                    }
                    else
                        firstSaid += ", a barrier store read back";
                    GC.KeepAlive(t);
                }
                catch (Exception e)
                {
                    ok = 0;
                    firstSaid = $"the barrier store failed ({e.GetType().Name}: {e.Message}): Il2CppInterop's plain stores are used";
                }
            }
            first = ok;
            if (ok <= 0)
                Log?.LogWarning("gc-safe stores: " + firstSaid);
            return first;
        }
    }

    // ------------------------------------------------------------ fields

    // obj.<property> = value for a string field of an IL2CPP class (Il2CppInterop's generated setter stores it without the barrier)
    internal static void SetField<T>(T obj, string property, string value) where T : Il2CppObjectBase
    {
        IntPtr o = IL2CPP.Il2CppObjectBaseToPtrNotNull(obj);
        int off = First() > 0 ? Offset(typeof(T), property) : 0;
        if (off <= 0 || off + IntPtr.Size > IL2CPP.il2cpp_object_get_size(o))
        {
            Plain(obj, typeof(T), property, value);
            return;
        }
        IL2CPP.il2cpp_gc_wbarrier_set_field(o, IntPtr.Add(o, off), IL2CPP.ManagedStringToIl2Cpp(value));
        GC.KeepAlive(obj);
        fields++;
    }

    // obj.<property> = value for a field of an IL2CPP class that holds an IL2CPP object (a List, a Material, an interface ...)
    internal static void SetField<T>(T obj, string property, Il2CppObjectBase value) where T : Il2CppObjectBase
    {
        IntPtr o = IL2CPP.Il2CppObjectBaseToPtrNotNull(obj);
        int off = First() > 0 ? Offset(typeof(T), property) : 0;
        if (off <= 0 || off + IntPtr.Size > IL2CPP.il2cpp_object_get_size(o))
        {
            Plain(obj, typeof(T), property, value);
            return;
        }
        IL2CPP.il2cpp_gc_wbarrier_set_field(o, IntPtr.Add(o, off), IL2CPP.Il2CppObjectBaseToPtr(value));
        GC.KeepAlive(obj);
        GC.KeepAlive(value);
        fields++;
    }

    // the field behind a generated property, once per (type, property): the IL2CPP field its own setter uses (Il2CppInterop keeps it in the
    // wrapper's static NativeFieldInfoPtr_<property>), taken only when it is an instance field that holds a reference
    static int Offset(Type t, string property)
    {
        lock (gate)
        {
            if (offsets.TryGetValue((t, property), out int off))
                return off;
            off = 0;
            string why = null;
            try
            {
                IntPtr field = IntPtr.Zero;
                for (var k = t; k != null && field == IntPtr.Zero; k = k.BaseType)
                {
                    var f = k.GetField("NativeFieldInfoPtr_" + property, BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
                    if (f != null && f.FieldType == typeof(IntPtr))
                        field = (IntPtr)f.GetValue(null);
                }
                if (field == IntPtr.Zero)
                    why = "no IL2CPP field behind it";
                else if ((IL2CPP.il2cpp_field_get_flags(field) & FIELD_ATTRIBUTE_STATIC) != 0)
                    why = "a static field";
                else
                {
                    IntPtr klass = IL2CPP.il2cpp_class_from_il2cpp_type(IL2CPP.il2cpp_field_get_type(field));
                    int at = (int)IL2CPP.il2cpp_field_get_offset(field);
                    if (klass == IntPtr.Zero || IL2CPP.il2cpp_class_is_valuetype(klass))
                        why = "not a reference field";
                    else if (at < Marshal.SizeOf<Il2CppInterop.Runtime.Runtime.Il2CppObject>() || at % IntPtr.Size != 0)
                        why = $"unexpected offset {at}";
                    else
                        off = at;
                }
            }
            catch (Exception e)
            {
                why = e.Message;
            }
            if (off <= 0)
                Log?.LogWarning($"gc-safe stores: {t.Name}.{property}: {why}; stored by its own setter (no GC barrier)");
            offsets[(t, property)] = off;
            return off;
        }
    }

    // the old way, through the generated property (no barrier): only when a barrier store cannot be made (First, Offset)
    static void Plain(object obj, Type t, string property, object value)
    {
        plain++;
        var p = t.GetProperty(property, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        if (p == null || !p.CanWrite)
            throw new MissingMemberException(t.FullName, property);
        p.SetValue(obj, value);
    }

    // ------------------------------------------------------------ the record (plugin start, LiveCheck)
    internal static string Report()
    {
        string inc;
        try { inc = il2cpp_gc_is_incremental() ? "on" : "off"; }
        catch (Exception e) { inc = "unknown (" + e.GetType().Name + ")"; }
        First();
        return $"incremental GC {inc}; {firstSaid}; barrier stores: {items} array items, {fields} fields; {plain} plain stores";
    }
}
