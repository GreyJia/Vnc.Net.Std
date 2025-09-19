using System;
using System.Collections.Generic;
using System.Text;

namespace Vnc.Net.Std
{
    public interface IVncHandler
    {
        void FramebufferUpdateHandle(IEnumerable<(RectangleHeader, byte[])> rectangles);
        void ResolutionUpdateHandle(int framebufferWidth, int framebufferHeight);
    }
}
