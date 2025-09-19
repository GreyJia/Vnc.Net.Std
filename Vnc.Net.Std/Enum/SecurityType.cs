using System;
using System.Collections.Generic;
using System.Text;

namespace Vnc.Net.Std
{
    public enum SecurityType
    {
        None = 1,
        VncAuthentication = 2,
        RA2 = 5,
        RA2ne = 6,
        Right = 16,
        Ultra = 17,
        TLS = 18
    }
}
