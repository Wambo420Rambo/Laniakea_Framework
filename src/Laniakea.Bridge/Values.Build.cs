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
            if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(List<>)) return type.GetGenericArguments()[0];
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
                value = node is List<object?> list ? list : node;
                return true;
            }

            if (type == typeof(string)) { if (node is not string text) return false; value = text; return true; }
            if (type == typeof(bool)) { if (node is not bool flag) return false; value = flag; return true; }
            if (type.IsEnum)
            {
                if (node is string name) return TryEnum(type, name, out value);

                if (node is double number) { value = Enum.ToObject(type, (long)number); return true; }
                return false;
            }

            if (type.IsPrimitive || type == typeof(decimal))
            {
                return node is double number && TryNumber(number, Type.GetTypeCode(type), out value);
            }

            if (Size(type) > 0 && node is Dictionary<string, object?> fields)
            {
                var numbers = new float[Size(type)];
                for (var i = 0; i < numbers.Length; i++)
                    numbers[i] = fields.TryGetValue(Axes[i], out var axis) && axis is double d ? (float)d : 0f;
                value = Activator.CreateInstance(type, numbers);
                return true;
            }

            var element = CollectionType(type);
            if (element is not null)
            {
                if (node is not List<object?> items) return false;
                var list = (IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(element))!;
                foreach (var item in items)
                {
                    if (!Build(element, item, out var built) && !(item is null && !element.IsValueType)) return false;
                    list.Add(built);
                }

                if (type.IsArray)
                {
                    var array = Array.CreateInstance(element, list.Count);
                    list.CopyTo(array, 0);
                    value = array;
                }
                else if (type.IsInstanceOfType(list))
                {
                    value = list;
                }
                else
                {
                    // IList<T> or IEnumerable<T>: a List<T> is one.
                    value = list;
                }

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

        // A JSON number as a primitive, rounded like Convert (to even) for integer types; out of range doesn't convert.
        private static bool TryNumber(double number, TypeCode code, out object? value)
        {
            value = null;
            if (double.IsNaN(number) && code is not (TypeCode.Single or TypeCode.Double)) return false;
            var whole = Math.Round(number);
            switch (code)
            {
                case TypeCode.Single: value = (float)number; return true;
                case TypeCode.Double: value = number; return true;
                case TypeCode.Decimal:
                    if (number < (double)decimal.MinValue || number > (double)decimal.MaxValue) return false;
                    value = (decimal)number; return true;
                case TypeCode.SByte: if (whole < sbyte.MinValue || whole > sbyte.MaxValue) return false; value = (sbyte)whole; return true;
                case TypeCode.Byte: if (whole < byte.MinValue || whole > byte.MaxValue) return false; value = (byte)whole; return true;
                case TypeCode.Int16: if (whole < short.MinValue || whole > short.MaxValue) return false; value = (short)whole; return true;
                case TypeCode.UInt16: if (whole < ushort.MinValue || whole > ushort.MaxValue) return false; value = (ushort)whole; return true;
                case TypeCode.Int32: if (whole < int.MinValue || whole > int.MaxValue) return false; value = (int)whole; return true;
                case TypeCode.UInt32: if (whole < uint.MinValue || whole > uint.MaxValue) return false; value = (uint)whole; return true;
                case TypeCode.Int64: if (whole < -9.2233720368547758E18 || whole >= 9.2233720368547758E18) return false; value = (long)whole; return true;
                case TypeCode.UInt64: if (whole < 0 || whole >= 1.8446744073709552E19) return false; value = (ulong)whole; return true;
                default: return false;
            }
        }

        // A small JSON writer and reader: the list format both packages share, with no dependencies.
    }
}
