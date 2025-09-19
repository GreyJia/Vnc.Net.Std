using System;
using System.Collections.Generic;
using System.Text;

namespace Vnc.Net.Std
{
    public struct ServerInitMessage
    {
        public ushort FramebufferWidth { get; set; }
        public ushort FramebufferHeight { get; set; }
        public PixelFormat PixelFormat { get; set; }
        public string Name { get; set; }

        public override string ToString()
        {
            return $"{FramebufferWidth}x{FramebufferHeight}\n{PixelFormat}\n{Name}";
        }

        public ServerInitMessage(ushort framebufferWith, ushort framebufferHeight, PixelFormat pixelFormat, string name)
        {
            FramebufferWidth = framebufferWith;
            FramebufferHeight = framebufferHeight;
            PixelFormat = pixelFormat;
            Name = name;
        }
    }
}
