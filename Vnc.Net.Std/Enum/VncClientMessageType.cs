using System;
using System.Collections.Generic;
using System.Text;

namespace Vnc.Net.Std
{
    enum VncClientMessageType
    {
        SetPixelFormat = 0,
        SetEncodings = 2,
        FramebufferUpdateRequest = 3,
        KeyEvent = 4,
        PointerEvent = 5,
        ClientCutText = 6
    }
}
