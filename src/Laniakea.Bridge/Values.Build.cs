using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;

namespace Laniakea.Bridge
{
    internal static partial class Values
    {
        private static Type? CollectionType(Type type)
        {
            if (type.IsArray) return type.GetElementType();
            if (type.IsGenericType && type.GetGenericTypeDefinition() is var generic &&
                (generic == typeof(List<>) || generic == typeof(IList<>) || generic == typeof(IReadOnlyList<>) ||
                 generic == typeof(ICollection<>) || generic == typeof(IReadOnlyCollection<>) || generic == typeof(IEnumerable<>)))
                return type.GetGenericArguments()[0];
            foreach (var contract in type.GetInterfaces())
                if (contract.IsGenericType && contract.GetGenericTypeDefinition() == typeof(IList<>))
                    return contract.GetGenericArguments()[0];
            return null;
        }

        private static bool Build(Type type, object? node, out object? value)
        {
            value = null;
            var underlying = Nullable.GetUnderlyingType(type);
            if (underlying is not null)
            {
                if (node is null) return true;
                if (!Build(underlying, node, out value)) return false;
                return true;
            }

            if (node is null)
            {
                if (type.IsValueType) return false;
                return true;
            }

            if (type == typeof(object))
            {
                value = Untyped(node);
                return true;
            }

            if (type == typeof(string)) { if (node is not string text) return false; value = text; return true; }
            if (type == typeof(bool)) { if (node is not bool flag) return false; value = flag; return true; }
            if (type.IsEnum)
            {
                if (node is string name) return TryEnum(type, name, out value);

                if (node is not JsonNumber number || !TryScalar(Type.GetTypeCode(type), number.Text, out var bits))
                    return false;
                value = Enum.ToObject(type, bits!);
                return true;
            }

            var scalar = Type.GetTypeCode(type);
            if (scalar is TypeCode.Char or TypeCode.DateTime)
                return node is string literal && TryScalar(scalar, literal, out value);
            if (scalar is TypeCode.Single or TypeCode.Double && node is string named &&
                named is "NaN" or "Infinity" or "-Infinity")
                return TryScalar(scalar, named, out value);
            if (type.IsPrimitive || type == typeof(decimal))
                return node is JsonNumber number && TryNumber(number, scalar, out value);

            if (Size(type) > 0 && node is Dictionary<string, object?> fields)
            {
                var numbers = new float[Size(type)];
                for (var i = 0; i < numbers.Length; i++)
                {
                    if (!fields.TryGetValue(Axes[i], out var axis)) continue;
                    if (!Build(typeof(float), axis, out var parsed)) return false;
                    numbers[i] = (float)parsed!;
                }
                value = Activator.CreateInstance(type, Array.ConvertAll(numbers, axis => (object)axis));
                return true;
            }

            var element = CollectionType(type);
            if (element is not null)
            {
                if (node is not List<object?> items) return false;
                var listType = typeof(List<>).MakeGenericType(element);
                if (!type.IsArray && !type.IsAssignableFrom(listType)) return false;
                var list = (IList)Activator.CreateInstance(listType)!;
                foreach (var item in items)
                {
                    if (!Build(element, item, out var built) && !(item is null && !element.IsValueType)) return false;
                    list.Add(built);
                }

                if (type.IsArray)
                {
                    if (type.GetArrayRank() != 1) return false;
                    var array = Array.CreateInstance(element, list.Count);
                    list.CopyTo(array, 0);
                    value = array;
                }
                else value = list;

                return true;
            }

            if (node is not Dictionary<string, object?> map) return false;
            var instance = Activator.CreateInstance(type)!;
            foreach (var pair in map)
            {
                const BindingFlags Flags = BindingFlags.Public | BindingFlags.Instance;
                var field = type.GetField(pair.Key, Flags | BindingFlags.IgnoreCase);
                if (field is not null && !field.IsInitOnly)
                {
                    if (!Build(field.FieldType, pair.Value, out var fieldValue)) return false;
                    field.SetValue(instance, fieldValue);
                    continue;
                }

                var property = type.GetProperty(pair.Key, Flags | BindingFlags.IgnoreCase);
                if (property is not null && property.CanWrite && property.GetIndexParameters().Length == 0)
                {
                    if (!Build(property.PropertyType, pair.Value, out var propertyValue)) return false;
                    property.SetValue(instance, propertyValue);
                }
            }

            value = instance;
            return true;
        }

        // Untyped lists and dictionaries have always exposed numbers as doubles.
        private static object? Untyped(object? node)
        {
            if (node is JsonNumber number) return number.Approximate;
            if (node is List<object?> items)
            {
                for (var i = 0; i < items.Count; i++) items[i] = Untyped(items[i]);
            }
            else if (node is Dictionary<string, object?> fields)
            {
                foreach (var key in new List<string>(fields.Keys)) fields[key] = Untyped(fields[key]);
            }
            return node;
        }

        // Wide integers (and decimals) must convert from the original JSON token.
        // Decimal can represent every signed and unsigned 64-bit integer exactly.
        private static bool TryExactNumber(JsonNumber number, TypeCode code, out object? value)
        {
            value = null;
            if (!decimal.TryParse(number.Text, NumberStyles.Float, Invariant, out var exact)) return false;
            if (code == TypeCode.Decimal) { value = exact; return true; }

            var whole = Math.Round(exact);
            if (code == TypeCode.Int64 && whole >= long.MinValue && whole <= long.MaxValue)
            {
                value = (long)whole;
                return true;
            }
            if (code == TypeCode.UInt64 && whole >= 0 && whole <= ulong.MaxValue)
            {
                value = (ulong)whole;
                return true;
            }
            return false;
        }

        // A JSON number as a primitive, rounded like Convert (to even) for integer types; out of range doesn't convert.
        private static bool TryNumber(JsonNumber token, TypeCode code, out object? value)
        {
            if (code is TypeCode.Int64 or TypeCode.UInt64 or TypeCode.Decimal)
                return TryExactNumber(token, code, out value);

            var number = token.Approximate;
            value = null;
            if (double.IsNaN(number) && code is not (TypeCode.Single or TypeCode.Double)) return false;
            var whole = Math.Round(number);
            switch (code)
            {
                case TypeCode.Single: value = (float)number; return true;
                case TypeCode.Double: value = number; return true;
                case TypeCode.SByte: if (whole < sbyte.MinValue || whole > sbyte.MaxValue) return false; value = (sbyte)whole; return true;
                case TypeCode.Byte: if (whole < byte.MinValue || whole > byte.MaxValue) return false; value = (byte)whole; return true;
                case TypeCode.Int16: if (whole < short.MinValue || whole > short.MaxValue) return false; value = (short)whole; return true;
                case TypeCode.UInt16: if (whole < ushort.MinValue || whole > ushort.MaxValue) return false; value = (ushort)whole; return true;
                case TypeCode.Int32: if (whole < int.MinValue || whole > int.MaxValue) return false; value = (int)whole; return true;
                case TypeCode.UInt32: if (whole < uint.MinValue || whole > uint.MaxValue) return false; value = (uint)whole; return true;
                default: return false;
            }
        }

        // A small JSON writer and reader: the list format both packages share, with no dependencies.
    }
}
