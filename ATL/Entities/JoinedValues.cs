using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;

namespace ATL
{
    /// <summary>
    /// View on a dictionary of multiple values where the values of each field are joined into a single string
    /// </summary>
    internal sealed class JoinedValues : IDictionary<string, string>
    {
        private readonly Func<char> separator;

        /// <summary>
        /// Underlying values
        /// </summary>
        public IDictionary<string, IList<string>> Values { get; }

        /// <summary>
        /// Construct a view on the given values
        /// </summary>
        /// <param name="values">Underlying values</param>
        /// <param name="separator">Supplies the separator to use between values</param>
        public JoinedValues(IDictionary<string, IList<string>> values, Func<char> separator)
        {
            Values = values;
            this.separator = separator;
        }

        private string join(IList<string> values) => string.Join(separator(), values);

        private IList<string> split(string key, string value)
        {
            if (string.IsNullOrEmpty(value)) return new List<string>();
            return MetaFieldInfo.CanHoldMultipleValues(key) ? [.. value.Split(separator())] : [value];
        }

        public string this[string key]
        {
            get => join(Values[key]);
            set => Values[key] = split(key, value);
        }

        public ICollection<string> Keys => Values.Keys;

        ICollection<string> IDictionary<string, string>.Values => [.. Values.Values.Select(join)];

        public int Count => Values.Count;

        public bool IsReadOnly => Values.IsReadOnly;

        public void Add(string key, string value) => Values.Add(key, split(key, value));

        public void Add(KeyValuePair<string, string> item) => Add(item.Key, item.Value);

        public void Clear() => Values.Clear();

        public bool Contains(KeyValuePair<string, string> item) => TryGetValue(item.Key, out var value) && value == item.Value;

        public bool ContainsKey(string key) => Values.ContainsKey(key);

        public void CopyTo(KeyValuePair<string, string>[] array, int arrayIndex)
        {
            foreach (var item in this) array[arrayIndex++] = item;
        }

        public bool Remove(string key) => Values.Remove(key);

        public bool Remove(KeyValuePair<string, string> item) => Contains(item) && Remove(item.Key);

        public bool TryGetValue(string key, out string value)
        {
            bool found = Values.TryGetValue(key, out var values);
            value = found ? join(values) : null;
            return found;
        }

        public IEnumerator<KeyValuePair<string, string>> GetEnumerator()
        {
            return Values.Select(field => new KeyValuePair<string, string>(field.Key, join(field.Value))).GetEnumerator();
        }

        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }
}
