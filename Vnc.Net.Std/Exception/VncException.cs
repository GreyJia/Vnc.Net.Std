using System;
using System.Collections.Generic;
using System.Text;

namespace Vnc.Net.Std
{
    public class VncException : Exception
    {
        public VncException() { }
        public VncException(string message) : base(message) { }
        public VncException(string message, Exception innerException) : base(message, innerException) { }
    }
}
