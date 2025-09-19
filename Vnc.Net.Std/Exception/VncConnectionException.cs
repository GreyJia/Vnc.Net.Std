using System;
using System.Collections.Generic;
using System.Text;

namespace Vnc.Net.Std
{
    public class VncConnectionException : VncException
    {
        public VncConnectionException() { }
        public VncConnectionException(string message) : base(message) { }
        public VncConnectionException(string message, Exception e) : base(message, e) { }
    }
    public class VncConnectException : VncException
    {

    }
}
