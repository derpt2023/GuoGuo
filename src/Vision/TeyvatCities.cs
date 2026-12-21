using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace GuoGuo
{
    internal sealed partial class TeyvatAtlas
    {
        readonly CitySheet cities;
        readonly Lazy<TeyvatAtlas> cityAtlas;

        // The city overlays have their own, magnified map art. Pack their reduced
        // pixels together for a single coarse search, then map back to Teyvat.
        sealed class City
        {
            public string LayerId { get; set; }
            public double Scale { get; set; }
            public double Left { get; set; }
            public double Top { get; set; }
            internal Rectangle Bounds;
        }

        sealed class CitySheet
        {
            public readonly int Width=2048;
            public int Height;
            public byte[] Pixels;
            public double OriginX, OriginY;
            public readonly List<City> Layers=new List<City>();
        }

        static TeyvatAtlas LoadCities(string directory)
        {
            try
            {
                // BetterGI's 22 x 19 Teyvat atlas places the world origin at
                // column 16, row 12, measured in 256-pixel tiles.
                var sheet=new CitySheet { OriginX=4096,OriginY=3072 };
                var metadata=new List<string>(Directory.GetFiles(directory,"city*_info.json"));
                metadata.Add(Path.Combine(directory,"template_match_studio_cities.json"));
                var names=new HashSet<string>();
                var blocks=new List<byte[]>();
                int x=60,y=60,row=0;
                foreach (string file in metadata)
                {
                    if (!File.Exists(file) || new FileInfo(file).Length>1024*1024) continue;
                    City[] list;
                    try { list=new JavaScriptSerializer().Deserialize<City[]>(File.ReadAllText(file)); }
                    catch (ArgumentException) { continue; }
                    if (list==null) continue;
                    foreach (var city in list)
                    {
                        if (city==null || city.Scale!=3 || !Regex.IsMatch(city.LayerId??"", @"^City_[0-9]+\z") ||
                            !names.Add(city.LayerId)) continue;
                        string image=Path.Combine(directory,city.LayerId+"_gray.webp");
                        if (!File.Exists(image)) continue;
                        int w,h;
                        byte[] block;
                        try { block=CityDecoder.Read(image,out w,out h); }
                        catch (COMException) { continue; }
                        if (block==null || w>sheet.Width-120) continue;
                        if (x+w>sheet.Width-60) { x=60; y+=row+8; row=0; }
                        if (y+h>8000) continue;
                        city.Bounds=new Rectangle(x,y,w,h);
                        sheet.Layers.Add(city);
                        blocks.Add(block);
                        x+=w+8;
                        row=Math.Max(row,h);
                    }
                }
                if (blocks.Count==0) return null;
                sheet.Height=(y+row+63)&~3;
                sheet.Pixels=new byte[sheet.Width*sheet.Height];
                for (int i=0;i<blocks.Count;i++)
                {
                    var rect=sheet.Layers[i].Bounds;
                    for (int j=0;j<rect.Height;j++)
                        Buffer.BlockCopy(blocks[i],j*rect.Width,sheet.Pixels,
                            (rect.Top+j)*sheet.Width+rect.Left,rect.Width);
                }
                return new TeyvatAtlas(null,sheet);
            }
            catch (Exception) { return null; } // Optional WIC WebP codec or metadata unavailable.
        }

        // Use built-in WIC. Release the native frame after each tile rather
        // than retaining full-resolution decoded images alongside the atlas.
        static class CityDecoder
        {
            const string Dll="windowscodecs.dll";
            [DllImport(Dll)] static extern int WICCreateImagingFactory_Proxy(int version,out IntPtr factory);
            [DllImport(Dll, CharSet=CharSet.Unicode, ExactSpelling=true)]
            static extern int IWICImagingFactory_CreateDecoderFromFilename_Proxy(IntPtr factory, string path, IntPtr vendor, uint access, int metadata, out IntPtr decoder);
            [DllImport(Dll)] static extern int IWICBitmapDecoder_GetFrame_Proxy(IntPtr decoder,int index,out IntPtr frame);
            [DllImport(Dll)] static extern int IWICBitmapSource_GetSize_Proxy(IntPtr bitmap,out int width,out int height);
            [DllImport(Dll)] static extern int IWICImagingFactory_CreateBitmapScaler_Proxy(IntPtr factory,out IntPtr scaler);
            [DllImport(Dll)] static extern int IWICBitmapScaler_Initialize_Proxy(IntPtr scaler,IntPtr bitmap,int width,int height,int mode);
            [DllImport(Dll)] static extern int WICConvertBitmapSource(ref Guid format,IntPtr source,out IntPtr bitmap);
            [DllImport(Dll)] static extern int IWICBitmapSource_CopyPixels_Proxy(IntPtr bitmap,IntPtr area,int stride,int size,[Out] byte[] pixels);

            public static byte[] Read(string path,out int width,out int height)
            {
                IntPtr factory=IntPtr.Zero,decoder=IntPtr.Zero,frame=IntPtr.Zero,scaler=IntPtr.Zero,gray=IntPtr.Zero;
                try
                {
                    Marshal.ThrowExceptionForHR(WICCreateImagingFactory_Proxy(0x0236,out factory));
                    Marshal.ThrowExceptionForHR(IWICImagingFactory_CreateDecoderFromFilename_Proxy(factory,path,IntPtr.Zero,0x80000000,0,out decoder));
                    Marshal.ThrowExceptionForHR(IWICBitmapDecoder_GetFrame_Proxy(decoder,0,out frame));
                    Marshal.ThrowExceptionForHR(IWICBitmapSource_GetSize_Proxy(frame,out width,out height));
                    width=(width+2)/4; height=(height+2)/4;
                    if (width<90 || height<90 || width>1600 || height>1600) return null;
                    Marshal.ThrowExceptionForHR(IWICImagingFactory_CreateBitmapScaler_Proxy(factory,out scaler));
                    Marshal.ThrowExceptionForHR(IWICBitmapScaler_Initialize_Proxy(scaler,frame,width,height,3));
                    var format=new Guid("6fddc324-4e03-4bfe-b185-3d77768dc908"); // GUID_WICPixelFormat8bppGray
                    Marshal.ThrowExceptionForHR(WICConvertBitmapSource(ref format,scaler,out gray));
                    var result=new byte[width*height];
                    Marshal.ThrowExceptionForHR(IWICBitmapSource_CopyPixels_Proxy(gray,IntPtr.Zero,width,result.Length,result));
                    return result;
                }
                finally
                {
                    if (gray!=IntPtr.Zero) Marshal.Release(gray);
                    if (scaler!=IntPtr.Zero) Marshal.Release(scaler);
                    if (frame!=IntPtr.Zero) Marshal.Release(frame);
                    if (decoder!=IntPtr.Zero) Marshal.Release(decoder);
                    if (factory!=IntPtr.Zero) Marshal.Release(factory);
                }
            }
        }

        Fix CityPosition(Fix match,double diameter)
        {
            if (match==null) return null;
            foreach (var city in cities.Layers)
            {
                Rectangle r=city.Bounds;
                if (!r.Contains(match.X,match.Y)) continue;
                double x=cities.OriginX-city.Left/4+(match.X-r.Left+.5)/city.Scale;
                double y=cities.OriginY-city.Top/4+(match.Y-r.Top+.5)/city.Scale;
                return new Fix { X=(int)Math.Round(x),Y=(int)Math.Round(y), preciseX=x,preciseY=y,
                    Scale=city.Scale,Score=match.Score,cityX=match.X,cityY=match.Y,diameter=diameter };
            }
            return null;
        }

        Fix TrackCity(MapFrame map,Fix previous)
        {
            var fine=Make(map,previous.diameter,1,width);
            if (fine.Points.Length<32 || fine.Power<3500) return null;
            var tracked=Refine(fine,previous.cityX,previous.cityY,16);
            return tracked.Score>.44 ? CityPosition(tracked,previous.diameter) : null;
        }

        Fix SearchCities(MapFrame map,double diameter)
        {
            var first=CityPosition(MatchLayer(map,diameter,null),diameter);
            if (first!=null && first.Score>.65) return first;
            // Some guides crop the outer 10% of the minimap for text labels.
            var cropped=CityPosition(MatchLayer(map,diameter*.90,null),diameter*.90);
            return first==null || (cropped!=null && cropped.Score>first.Score) ? cropped : first;
        }
    }
}
