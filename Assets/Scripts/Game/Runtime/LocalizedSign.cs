using System;
using PCShopSell.Game.UI;
using UnityEngine;
using UnityEngine.UI;

namespace PCShopSell.Game.Runtime
{
    public sealed class LocalizedSign : MonoBehaviour
    {
        [SerializeField] private Text _label;
        [SerializeField] private string _source;
        [SerializeField] private bool _formatted;
        [SerializeField] private string _argument;

        private Func<string> _liveCopy;
        private string _rendered;

        public bool CanBake => _label != null && _source != null && _liveCopy == null;

        private void Awake() => Refresh();

        internal void Initialize(Text label, string source, bool formatted = false, string argument = null)
        {
            _label = label;
            _source = source;
            _formatted = formatted;
            _argument = argument;
            Refresh();
        }

        internal void Initialize(Text label, Func<string> copy)
        {
            _label = label;
            _liveCopy = copy;
            Refresh();
        }

        internal void Refresh()
        {
            if (_label == null) return;
            _label.font = Ui.Font;
            if (_rendered != null && _label.text != _rendered) return;
            _rendered = (_liveCopy != null ? _liveCopy()
                : _formatted ? GameText.Format(_source, GameText.Translate(_argument))
                : GameText.Translate(_source)) ?? "";
            _label.text = _rendered;
        }
    }
}
