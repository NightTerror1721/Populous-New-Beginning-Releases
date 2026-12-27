using System;
using System.Collections.Generic;
using Populous.Data.Definitions;
using Populous.Data.Ui;
using Populous.Simulation.Messages;
using Populous.UI.Hud;
using Populous.UI.Hud.Rendering;
using Populous.UI.Text;
using Populous.UI.Theme;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Populous.UI.Messages
{
    /// <summary>The colour of tribe index <paramref name="tribe"/>; false when there is none.</summary>
    public delegate bool TribeColourSource(int tribe, out Color32 colour);
}
