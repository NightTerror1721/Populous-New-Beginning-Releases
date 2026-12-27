using System;
using System.Collections.Generic;
using UnityEngine;

namespace Populous.UI.Inspection
{
    /// <summary>The lines of one area of the panel, reused from refresh to refresh; those not used this time are hidden.</summary>
    internal sealed class InspectorWidgetPool
    {
        private readonly List<InspectorWidget> _widgets = new List<InspectorWidget>(64);
        private readonly Transform _parent;
        private readonly Action<InspectorWidget> _clicked;
        private int _used;

        public InspectorWidgetPool(Transform parent, Action<InspectorWidget> clicked)
        {
            _parent = parent;
            _clicked = clicked;
        }

        /// <summary>Starts a refresh.</summary>
        public void Begin() => _used = 0;

        /// <summary>The next line.</summary>
        public InspectorWidget Next()
        {
            if (_used == _widgets.Count)
            {
                _widgets.Add(new InspectorWidget(_parent, _clicked));
            }

            return _widgets[_used++];
        }

        /// <summary>Hides the parts and the lines this refresh did not use.</summary>
        public void End()
        {
            for (int i = 0; i < _used; i++)
            {
                _widgets[i].Finish();
            }

            for (int i = _used; i < _widgets.Count; i++)
            {
                _widgets[i].Hide();
            }
        }
    }
}
