using System;
using System.Collections.Generic;
using System.Text;

namespace Vnc.Net.Std
{
    public enum VncServerMessageType
    {
        FramebufferUpdate = 0,
        SetColorMapEntries = 1,
        Bell = 2,
        ServerCutText = 3
    }
}
