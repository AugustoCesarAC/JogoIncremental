using System;
using System.Collections.Generic;
using UnityEngine.UIElements;

namespace JogoIncremental
{
    /// <summary>
    /// Traduz elementos estáticos do UXML marcados com <c>#chave</c> via <see cref="Loc.Get"/>
    /// e reaplica automaticamente quando <see cref="Loc.LanguageChanged"/> dispara.
    /// </summary>
    public sealed class LocalizedTree : IDisposable
    {
        readonly Dictionary<TextElement, string> _keys = new Dictionary<TextElement, string>();
        bool _subscribed;

        public LocalizedTree(VisualElement root, bool autoUpdateOnLanguageChanged = true)
        {
            if (root != null)
            {
                root.Query<TextElement>().ForEach(element =>
                {
                    if (element.text != null && element.text.StartsWith("#", StringComparison.Ordinal) && element.text.Length > 1)
                        _keys[element] = element.text.Substring(1);
                });
            }

            Apply();

            if (autoUpdateOnLanguageChanged)
            {
                Loc.LanguageChanged += Apply;
                _subscribed = true;
            }
        }

        public int Count => _keys.Count;

        public void Apply()
        {
            foreach (KeyValuePair<TextElement, string> pair in _keys)
            {
                if (pair.Key != null)
                    pair.Key.text = Loc.Get(pair.Value);
            }
        }

        public void Dispose()
        {
            if (!_subscribed)
                return;
            Loc.LanguageChanged -= Apply;
            _subscribed = false;
        }
    }
}
