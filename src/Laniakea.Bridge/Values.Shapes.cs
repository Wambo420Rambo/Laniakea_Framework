using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;

namespace Laniakea.Bridge
{
    // The shapes the menu's System.Text.Json writes inside lists that need more than a
    // list: JSON member names, dictionaries, sets and byte arrays.
    internal static partial class Values
    {
        private const BindingFlags Public = BindingFlags.Public | BindingFlags.Instance;

        /// <summary>
        /// The name System.Text.Json gives a member: its [JsonPropertyName], else its own name.
        /// The attribute is found by name: this package doesn't reference System.Text.Json.
        /// </summary>
        internal static string JsonName(MemberInfo member)
        {
            foreach (var attribute in member.GetCustomAttributes(false))
            {
                var type = attribute.GetType();
                if (type.Name == "JsonPropertyNameAttribute" && type.GetProperty("Name")?.GetValue(attribute, null) is string name)
                    return name;
            }

            return member.Name;
        }

        // The member a JSON key fills: its JSON name exactly, else in any case (the menu reads any case too).
        private static MemberInfo? MemberFor(Type type, string key)
        {
            MemberInfo? loose = null;
            foreach (var field in type.GetFields(Public))
            {
                if (field.IsInitOnly) continue;
                var name = JsonName(field);
                if (name == key) return field;
                if (loose is null && string.Equals(name, key, StringComparison.OrdinalIgnoreCase)) loose = field;
            }

            foreach (var property in type.GetProperties(Public))
            {
                if (!property.CanWrite || property.GetIndexParameters().Length > 0) continue;
                var name = JsonName(property);
                if (name == key) return property;
                if (loose is null && string.Equals(name, key, StringComparison.OrdinalIgnoreCase)) loose = property;
            }

            return loose;
        }

        private static bool Fill(object instance, MemberInfo member, object? node)
        {
            if (member is FieldInfo field)
            {
                if (!Build(field.FieldType, node, out var fieldValue)) return false;
                field.SetValue(instance, fieldValue);
                return true;
            }

            var property = (PropertyInfo)member;
            if (!Build(property.PropertyType, node, out var propertyValue)) return false;
            property.SetValue(instance, propertyValue, null);
            return true;
        }

        // Dictionary<K,V>, IDictionary<K,V> and IReadOnlyDictionary<K,V>: the key and value types.
        private static Type[]? DictionaryTypes(Type type)
        {
            if (!type.IsGenericType) return null;
            var generic = type.GetGenericTypeDefinition();
            return generic == typeof(Dictionary<,>) || generic == typeof(IDictionary<,>) || generic == typeof(IReadOnlyDictionary<,>)
                ? type.GetGenericArguments()
                : null;
        }

        // A JSON object as a dictionary. A key or value that doesn't convert refuses the whole value.
        private static bool TryDictionary(Type type, Type[] types, object node, out object? value)
        {
            value = null;
            if (node is not Dictionary<string, object?> map) return false;
            var made = typeof(Dictionary<,>).MakeGenericType(types);
            if (!type.IsAssignableFrom(made)) return false;
            var dictionary = (IDictionary)Activator.CreateInstance(made)!;
            foreach (var pair in map)
            {
                object? key;
                if (types[0] == typeof(string)) key = pair.Key;
                else if (types[0].IsEnum ? !TryEnum(types[0], pair.Key, out key) : !TryScalar(Type.GetTypeCode(types[0]), pair.Key, out key))
                    return false;
                if (key is null || !Build(types[1], pair.Value, out var item)) return false;
                dictionary[key] = item;
            }

            value = dictionary;
            return true;
        }

        // HashSet<T> and ISet<T> are read as lists and made into a set.
        private static bool IsSet(Type type, Type element) =>
            type.IsGenericType && type.GetGenericArguments()[0] == element &&
            (type.GetGenericTypeDefinition() == typeof(HashSet<>) || type.GetGenericTypeDefinition() == typeof(ISet<>));

        private static object MakeSet(Type element, IList items) =>
            Activator.CreateInstance(typeof(HashSet<>).MakeGenericType(element), items)!;

        // A byte[] is a JSON array of numbers; an older menu sent it as Base64.
        private static bool TryBase64(Type type, object? node, out object? value)
        {
            value = null;
            if (type != typeof(byte[]) || node is not string text) return false;
            try
            {
                value = Convert.FromBase64String(text.Trim());
                return true;
            }
            catch (FormatException)
            {
                return false;
            }
        }
    }
}
