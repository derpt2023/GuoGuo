using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace GuoGuo
{
    // Source dimensions and a quarter-size gray plane, rounded per axis.
    internal sealed class LayerBitmap
    {
        internal int Width, Height;
        internal byte[] Pixels;
    }

    internal sealed partial class TeyvatAtlas
    {
        readonly Func<string,LayerBitmap> readLayer;
        readonly CitySheet cities;
        readonly Lazy<TeyvatAtlas> cityAtlas;
        readonly string directory;
        TeyvatAtlas nearby;
        Fix nearbyOrigin, recentGame, recentGuide;

        // City and underground overlays have independent map art and scales.
        // Pack reduced pixels for one coarse search, then map back to Teyvat.
        sealed class City
        {
            public City() { Left=Top=Double.NaN; }
            public string LayerId { get; set; }
            public double Scale { get; set; }
            public double Left { get; set; }
            public double Top { get; set; }
            internal double StepX, StepY;
            internal Rectangle Bounds;

            internal bool Valid(bool floor)
            {
                if(!(Math.Abs(Left)<100000 && Math.Abs(Top)<100000) ||
                    String.IsNullOrEmpty(LayerId) || LayerId.Length>64) return false;
                if(!floor) return Scale==3 && Regex.IsMatch(LayerId,@"^City_[0-9]+\z");
                // Some underwater areas use a 1:1 layer. Layer IDs may
                // specify a signed floor or an explicit scale suffix.
                return (Scale==1 || Scale==2 || Scale==3) &&
                    Regex.IsMatch(LayerId,@"^LayeredMap_[0-9]+(?:_-?[0-9]+|_scale_[12])?\z");
            }

            internal bool Near(Fix origin,int sourceWidth,int sourceHeight)
            {
                if(origin==null) return true;
                double dx=Left-(OriginX-origin.WorldX)*4;
                double dy=Top-(OriginY-origin.WorldY)*4;
                return dx>=-60 && dy>=-60 && dx<=sourceWidth/Scale+60 && dy<=sourceHeight/Scale+60;
            }

            internal bool Measure(Fix origin, int sourceWidth, int sourceHeight, out int w, out int h)
            {
                w=(sourceWidth+2)/4; h=(sourceHeight+2)/4;
                if(w<90 || h<90 || sourceWidth>MaxLayerPixels || sourceHeight>MaxLayerPixels ||
                    !Near(origin,sourceWidth,sourceHeight)) return false;
                // Some source dimensions are not divisible by four.
                StepX=sourceWidth/(4.0*w*Scale);
                StepY=sourceHeight/(4.0*h*Scale);
                return true;
            }
        }

        // BetterGI's 22 x 19 Teyvat atlas places the world origin at
        // column 16, row 12, measured in 256-pixel tiles.
        const double OriginX=4096,OriginY=3072;
        const int MaxLayerPixels=6400;

        sealed class CitySheet
        {
            public readonly int Width=2048;
            public int Height;
            public byte[] Pixels;
            public readonly List<City> Layers=new List<City>();
        }

        static City[] ReadMetadata(string file)
        {
            try
            {
                if(!File.Exists(file) || new FileInfo(file).Length>1024*1024) return null;
                return new JavaScriptSerializer().Deserialize<City[]>(File.ReadAllText(file));
            }
            catch(ArgumentException) { return null; }
            catch(InvalidOperationException) { return null; }
            catch(FormatException) { return null; }
            catch(OverflowException) { return null; }
            catch(IOException) { return null; }
            catch(UnauthorizedAccessException) { return null; }
        }

        TeyvatAtlas LoadCities(string directory,Fix origin=null)
        {
            try
            {
                var sheet=new CitySheet();
                bool floor=origin!=null;
                var metadata=new List<string>(Directory.GetFiles(directory,floor ? "layer_map*info*.json" : "city*_info.json"));
                metadata.Sort(StringComparer.OrdinalIgnoreCase);
                metadata.Add(Path.Combine(directory,floor ? "template_match_studio_layers.json" : "template_match_studio_cities.json"));
                var names=new HashSet<string>();
                var blocks=new List<byte[]>();
                int x=60,y=60,row=0;
                foreach (string file in metadata)
                {
                    var list=ReadMetadata(file);
                    if (list==null) continue;
                    foreach (var city in list)
                    {
                        if (city==null || !city.Valid(floor) || !city.Near(origin,MaxLayerPixels,MaxLayerPixels) ||
                            !names.Add(city.LayerId)) continue;
                        string image=Path.Combine(directory,city.LayerId+"_gray.webp");
                        if (!File.Exists(image)) continue;
                        int w,h;
                        byte[] block;
                        try { block=CityDecoder.Read(image,city,origin,out w,out h); }
                        catch (COMException)
                        {
                            var layer=readLayer==null ? null : readLayer(image);
                            if(layer==null || !city.Measure(origin,layer.Width,layer.Height,out w,out h) ||
                                layer.Pixels==null || layer.Pixels.Length!=w*h) continue;
                            block=layer.Pixels;
                        }
                        catch (IOException) { continue; }
                        catch (UnauthorizedAccessException) { continue; }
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

            public static byte[] Read(string path,City city,Fix origin,out int width,out int height)
            {
                IntPtr factory=IntPtr.Zero,decoder=IntPtr.Zero,frame=IntPtr.Zero,scaler=IntPtr.Zero,gray=IntPtr.Zero;
                try
                {
                    Marshal.ThrowExceptionForHR(WICCreateImagingFactory_Proxy(0x0236,out factory));
                    Marshal.ThrowExceptionForHR(IWICImagingFactory_CreateDecoderFromFilename_Proxy(factory,path,IntPtr.Zero,0x80000000,0,out decoder));
                    Marshal.ThrowExceptionForHR(IWICBitmapDecoder_GetFrame_Proxy(decoder,0,out frame));
                    Marshal.ThrowExceptionForHR(IWICBitmapSource_GetSize_Proxy(frame,out width,out height));
                    // The largest lake extends over 3 km from its corner.
                    // Check actual bounds before scaling or copying pixels.
                    if(!city.Measure(origin,width,height,out width,out height)) return null;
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

        Fix CityPosition(Fix match)
        {
            if (match==null) return null;
            foreach (var city in cities.Layers)
            {
                Rectangle r=city.Bounds;
                if (!r.Contains(match.X,match.Y)) continue;
                double x=OriginX-city.Left/4+(match.WorldX-r.Left)*city.StepX;
                double y=OriginY-city.Top/4+(match.WorldY-r.Top)*city.StepY;
                return new Fix { X=(int)Math.Round(x),Y=(int)Math.Round(y), preciseX=x,preciseY=y,
                    FloorId=city.LayerId.StartsWith("LayeredMap_",StringComparison.Ordinal) ? city.LayerId : null,
                    Scale=city.Scale,Score=match.Score,cityX=match.X,cityY=match.Y,diameter=match.diameter,layer=this };
            }
            return null;
        }

    }
}
