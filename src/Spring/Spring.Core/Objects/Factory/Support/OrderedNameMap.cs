/*
 * Copyright 2002-2026 the original author or authors.
 *
 * Licensed under the Apache License, Version 2.0 (the "License");
 * you may not use this file except in compliance with the License.
 * You may obtain a copy of the License at
 *
 *      http://www.apache.org/licenses/LICENSE-2.0
 *
 * Unless required by applicable law or agreed to in writing, software
 * distributed under the License is distributed on an "AS IS" BASIS,
 * WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
 * See the License for the specific language governing permissions and
 * limitations under the License.
 */

namespace Spring.Objects.Factory.Support;

/// <summary>
/// Values by name, in the order in which the names were added. Setting the value of a name that is there keeps its place.
/// </summary>
/// <remarks>
/// <see cref="System.Collections.Specialized.OrderedDictionary"/> goes through its names to find that place and to remove
/// a name, so that creating and destroying many singletons would cost their number squared. Here the cost for one name
/// does not grow with the number of names. Several threads can read an instance while none writes it.
/// </remarks>
[Serializable]
internal sealed class OrderedNameMap
{
    // where each name is in _entries
    private readonly Dictionary<string, int> _positions;

    // a removed name leaves an entry without a name, so that the others stay where they are until there are too many
    private readonly List<(string Name, object Value)> _entries = new List<(string Name, object Value)>();

    public OrderedNameMap(IEqualityComparer<string> comparer)
    {
        _positions = new Dictionary<string, int>(comparer);
    }

    public int Count => _positions.Count;

    /// <summary>
    /// The value of the name, or <c>null</c> if the name is not there.
    /// </summary>
    public object this[string name]
    {
        get => _positions.TryGetValue(name, out int position) ? _entries[position].Value : null;
        set
        {
            if (_positions.TryGetValue(name, out int position))
            {
                _entries[position] = (name, value);
            }
            else
            {
                _positions.Add(name, _entries.Count);
                _entries.Add((name, value));
            }
        }
    }

    public bool Contains(string name) => _positions.ContainsKey(name);

    public bool Remove(string name)
    {
        if (!_positions.TryGetValue(name, out int position))
        {
            return false;
        }

        _positions.Remove(name);
        _entries[position] = default;

        // at least as many names were removed as this goes through, which pays for it
        if (_entries.Count > 2 * _positions.Count)
        {
            Compact();
        }

        return true;
    }

    /// <summary>
    /// A copy of the names, in order.
    /// </summary>
    public string[] Keys
    {
        get
        {
            var keys = new string[Count];
            int i = 0;
            foreach ((string name, object _) in _entries)
            {
                if (name != null)
                {
                    keys[i++] = name;
                }
            }

            return keys;
        }
    }

    /// <summary>
    /// A copy of the names with their values, in order.
    /// </summary>
    public KeyValuePair<string, object>[] ToArray()
    {
        var pairs = new KeyValuePair<string, object>[Count];
        int i = 0;
        foreach ((string name, object value) in _entries)
        {
            if (name != null)
            {
                pairs[i++] = new KeyValuePair<string, object>(name, value);
            }
        }

        return pairs;
    }

    private void Compact()
    {
        int kept = 0;
        for (int i = 0; i < _entries.Count; i++)
        {
            (string Name, object Value) entry = _entries[i];
            if (entry.Name != null)
            {
                _positions[entry.Name] = kept;
                _entries[kept++] = entry;
            }
        }

        _entries.RemoveRange(kept, _entries.Count - kept);
    }
}
