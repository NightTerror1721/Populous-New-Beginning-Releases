using System;
using Populous.Data.Ui;
using UnityEngine;

namespace Populous.UI.Messages
{
    /// <summary>A button of the open message box.</summary>
    public enum MessageBoxButton
    {
        /// <summary>OK (text 227): closes (zooms if the kind says, deletes if the kind says).</summary>
        Ok = 0,

        /// <summary>Delete (text 323).</summary>
        Delete = 1,

        /// <summary>Save (text 278; the end-of-level box).</summary>
        Save = 2,

        /// <summary>Exit (text 279; the end-of-level box).</summary>
        Exit = 3,
    }
}
