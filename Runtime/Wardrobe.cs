using System;
using System.IO;
using System.Collections.Generic;
using System.Reflection;
using GHPC.World;
using MelonLoader;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Kare.BV
{
    // Per variant. Menus can instantiate a display unit before Weather.Awake.
    // Poll once for the whole pack and rebind just the affected shared maps.
    internal sealed class Wardrobe
    {
        internal static readonly Dictionary<string,Wardrobe> All = new Dictionary<string,Wardrobe>();
        static readonly int snowLevel=Shader.PropertyToID("_Global_SnowLevel");
        static readonly FieldInfo weatherTVE=typeof(Weather).GetField("_tveManager",BindingFlags.NonPublic|BindingFlags.Instance);
        static readonly FieldInfo seasonControl=weatherTVE?.FieldType.GetField("seasonControl",BindingFlags.NonPublic|BindingFlags.Public|BindingFlags.Instance);
        static int climate;
        static float next;
        readonly MelonPreferences_Entry<string> season;
        readonly MelonPreferences_Entry<bool> summer,autumn,winter,white,barrel;
        internal int Dye {get;private set;}
        internal int Coat {get;private set;}
        internal bool Visible {get;private set;}
        internal bool Tube {get;private set;}
        internal static void Register(string key,MelonPreferences_Category settings,string prefix="")
        {
            All[key]=new Wardrobe(settings,prefix);
        }
        Wardrobe(MelonPreferences_Category settings,string prefix)
        {
            season=settings.CreateEntry(prefix+"Appearance Season","Auto",description:"外观季节。Auto 跟随场景，Summer 春夏，Autumn 深秋，Winter 雪地。");
            summer=settings.CreateEntry(prefix+"Summer Camouflage Net",true,description:"春夏季绿色伪装网。");
            autumn=settings.CreateEntry(prefix+"Autumn Camouflage Net",true,description:"秋季枯叶伪装网。");
            winter=settings.CreateEntry(prefix+"Winter Camouflage Net",true,description:"冬季雪地伪装网。");
            white=settings.CreateEntry(prefix+"Winter Paint",true,description:"雪地使用磨损白色涂装。关闭后雪地仍可单独挂网。");
            barrel=settings.CreateEntry(prefix+"Barrel Net",true,description:"挂网时同时安装主炮炮管网套。");
            Resolve();
        }
        static bool Is(string a,string b) => string.Equals(a,b,StringComparison.OrdinalIgnoreCase);
        void Resolve()
        {
            string s=season.Value?.Trim();
            Dye=Is(s,"Winter")?2:Is(s,"Autumn")?1:Is(s,"Summer")?0:climate;
            Visible=(Dye==2?winter:Dye==1?autumn:summer).Value;
            Tube=barrel.Value;
            Coat=Dye==2 && white.Value?3:0;
        }
        static int Read()
        {
            var w=Weather.Instance;
            float level=Shader.GetGlobalFloat(snowLevel);
            if((w&&w.IsWinter)||level>(climate==2?.62f:.72f)) return 2;
            if(w && seasonControl!=null) {
                var tve=weatherTVE.GetValue(w) as Object;
                if(tve && seasonControl.GetValue(tve) is float t && t>=2.58f && t<3.48f)return 1;
            }
            return 0;
        }
        internal static bool Check(float now)
        {
            if(now<next)return false;
            next=now+.42f;
            try {climate=Read();}
            catch {climate=Shader.GetGlobalFloat(snowLevel)>.72f?2:0;}
            foreach(var v in All.Values)v.Resolve();
            return true;
        }
    }

    internal sealed partial class AssetSet
    {
        readonly Dictionary<Material,string> paints=new Dictionary<Material,string>();
        readonly Dictionary<string,Texture2D> applied=new Dictionary<string,Texture2D>();
        readonly HashSet<string> missing=new HashSet<string>();
        int coat=-1;
        Wardrobe Style => Wardrobe.All[variant.Key];
        static bool Painted(Mat m) => !string.IsNullOrEmpty(m.albedo) && (m.name.Contains("camo_green")&&!m.name.StartsWith("smooth_barrel",StringComparison.Ordinal));
        void TrackCoat(Mat m,Material mat) { if(Painted(m))paints[mat]=m.albedo; }
        Texture2D BodyColor(Mat m)
        {
            if(!Painted(m))return LoadTexture(m.albedo,false);
            if(coat<0)coat=Style.Coat;
            return Finish(m.albedo);
        }
        Texture2D Finish(string key)
        {
            if(applied.TryGetValue(key,out var t))return t;
            if(coat==0)return applied[key]=LoadTexture(key,false);
            string token=coat+"#"+key;
            if(!missing.Contains(token)) {
                try {
                    var path=Path.Combine(directory,"Seasonal","Snow_"+key+".bc");
                    using(var f=new BinaryReader(File.OpenRead(path))) {
                        int w=f.ReadInt32(),h=f.ReadInt32(),encoding=f.ReadInt32(),mips=f.ReadInt32();
                        if(w<1||h<1||w>4096||h>4096||encoding!=1||mips<1||mips>13)throw new InvalidDataException(key);
                        int bytes=0;
                        for(int i=0;i<mips;i++)bytes+=((Math.Max(1,w>>i)+3)>>2)*((Math.Max(1,h>>i)+3)>>2)*8;
                        if(f.BaseStream.Length!=16L+bytes)throw new InvalidDataException(path);
                        byte[] data=f.ReadBytes(bytes);
                        t=new Texture2D(w,h,TextureFormat.DXT1,mips,false);
                        t.name=variant.Key+" coat "+coat+" "+key;
                        t.ignoreMipmapLimit=true;
                        t.filterMode=FilterMode.Trilinear;t.anisoLevel=12;t.wrapMode=TextureWrapMode.Repeat;
                        t.mipMapBias=-.1f;
                        t.LoadRawTextureData(data);
                        t.Apply(false,true);
                        return applied[key]=t;
                    }
                }catch(Exception e){
                    if(t)Object.Destroy(t);
                    missing.Add(token);
                    MelonLogger.Warning("["+variant.Key+"] original finish retained for "+key+" ("+e.Message+")");
                }
            }
            return applied[key]=LoadTexture(key,false);
        }
        void FreeCoat()
        {
            foreach(var item in applied)
                if(item.Value&&(!textures.TryGetValue(item.Key,out var original)||original!=item.Value))
                    Object.Destroy(item.Value);
            applied.Clear();
        }
        internal void CheckCoat()
        {
            int selected=Style.Coat;
            if(coat==selected||coat<0)return;
            FreeCoat();coat=selected;
            foreach(var p in paints){
                var m=p.Key;if(!m)continue;
                var t=Finish(p.Value);
                if(m.HasProperty("_Albedo")){
                    m.SetTexture("_Albedo",t);
                    if(m.HasProperty("_CamoLayer"))m.SetTexture("_CamoLayer",t);
                }else m.mainTexture=t;
            }
        }

    }
}
