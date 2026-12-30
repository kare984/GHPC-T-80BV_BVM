using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using Object=UnityEngine.Object;

namespace Kare.BV
{
    // One immutable map per model and group. Effects are indexed by the same
    // exterior part names as the native armour visuals, in rig-local space.
    internal sealed class TearMap
    {
        internal sealed class Cut
        {
            internal ushort[] triangles, corners;
            internal byte[] charred, raised;
        }
        internal readonly Dictionary<string,Cut> records=new Dictionary<string,Cut>(StringComparer.Ordinal);
        internal readonly ushort[] attach, pins;
        internal readonly Vector3[] vertices,normals;
        internal readonly Color32[] colors;
        internal readonly int[] indices;
        internal readonly Mesh source;
        static ushort[] Read(BinaryReader s,int n)
        {
            if(n<0||n>196605)throw new InvalidDataException("Net map count");
            var a=new ushort[n];Buffer.BlockCopy(s.ReadBytes(n*2),0,a,0,n*2);return a;
        }
        internal TearMap(Mesh original,TextAsset data)
        {
            source=original;
            using(var s=new BinaryReader(new MemoryStream(data.bytes))){
                if(s.ReadInt32()!=0x4D524554)throw new InvalidDataException("Net map header");
                int n=s.ReadInt32(),m=s.ReadInt32(),count=s.ReadInt32(),lugs=s.ReadInt32(),panels=s.ReadInt32();
                if(n!=original.vertexCount || m*3!=original.GetIndexCount(0) || !original.isReadable ||
                    count<1 || count>128)throw new InvalidDataException(original.name);
                attach=Read(s,n);pins=Read(s,lugs*3);Read(s,panels*2);
                for(int j=0;j<count;j++){
                    string key=s.ReadString();
                    int fi=s.ReadInt32(),vi=s.ReadInt32();
                    if(fi>m||vi>n)throw new InvalidDataException(key);
                    records.Add(key,new Cut{triangles=Read(s,fi),corners=Read(s,vi),charred=s.ReadBytes(vi),raised=s.ReadBytes(vi)});
                }
                if(s.BaseStream.Position!=s.BaseStream.Length)throw new InvalidDataException(original.name);
            }
            vertices=original.vertices;normals=original.normals;
            colors=original.colors32;indices=original.triangles;
            for(int i=0;i<attach.Length;i++)
                if(colors[attach[i]].r!=0)throw new InvalidDataException(original.name+" order");
        }
    }

    // Damage edits only this vehicle's copy. Merge repeated events and rebuild
    // once on the next visible frame. Far and near select from the same tears.
    internal sealed class Fray
    {
        readonly TearMap map;
        internal Mesh Live {get;private set;}
        readonly bool[] torn;
        readonly byte[] shade,curl;
        int[] close,far;
        bool pending,distant;
        internal int Hits {get;private set;}
        internal Fray(TearMap source)
        {
            map=source;
            torn=new bool[map.indices.Length/3];
            shade=new byte[map.vertices.Length];curl=new byte[shade.Length];
        }
        internal void Add(TearMap.Cut patch)
        {
            foreach(var index in patch.triangles)torn[index]=true;
            for(int i=0;i<patch.corners.Length;i++){
                int v=patch.corners[i];
                if(patch.charred[i]>shade[v])shade[v]=patch.charred[i];
                if(patch.raised[i]>curl[v])curl[v]=patch.raised[i];
            }
            ++Hits;
            pending=true;
        }
        static int Root(int[] parent,int i)
        {
            while(parent[i]!=i){
                parent[i]=parent[parent[i]];
                i=parent[i];
            }
            return i;
        }
        void Rebuild()
        {
            int n=shade.Length;
            var parent=new int[n];var fixedToSkin=new bool[n];var removed=new bool[n];
            var tri=map.indices;var src=map.colors;
            for(int i=0;i<n;i++)parent[i]=i;
            for(int f=0,i=0;i<tri.Length;f++,i+=3){
                int a=tri[i],b=tri[i+1],c=tri[i+2];
                if(torn[f]){removed[a]=removed[b]=removed[c]=true;continue;}
                if(src[a].r!=0)continue;
                int root=Root(parent,a);
                parent[Root(parent,b)]=root;
                parent[Root(parent,c)]=root;
            }
            var pins=map.pins;
            for(int i=0;i<pins.Length;i+=3)
                for(int u=pins[i+1];u<pins[i+2];u++)
                    if(!removed[u]){ fixedToSkin[Root(parent,pins[i])]=true;break; }
            for(int i=0;i<n;i++)removed[i]=!fixedToSkin[Root(parent,map.attach[i])];
            var full=new List<int>(tri.Length);
            var simple=new List<int>(tri.Length/3);
            for(int f=0,i=0;i<tri.Length;f++,i+=3){
                if(torn[f])continue;
                int a=tri[i],b=tri[i+1],c=tri[i+2];
                if(removed[a]||removed[b]||removed[c])continue;
                full.Add(a);full.Add(b);full.Add(c);
                if(src[a].r==0){simple.Add(a);simple.Add(b);simple.Add(c);}
            }
            close=full.ToArray();far=simple.ToArray();
            if(!Live){
                Live=Object.Instantiate(map.source);
                Live.name=map.source.name+" torn";
            }
            var paint=(Color32[])src.Clone();
            var pos=(Vector3[])map.vertices.Clone();
            for(int i=0;i<n;i++){
                paint[i].b=(byte)((paint[i].b*(255-shade[i])+127)/255);
                pos[i]+=map.normals[i]*(curl[i]*(.021f/255f));
            }
            Live.vertices=pos;
            Live.colors32=paint;
        }
        internal Mesh Select(bool low)
        {
            if(pending)Rebuild();
            if(pending||distant!=low) {
                Live.SetTriangles(low?far:close,0,false);
                pending=false;distant=low;
            }
            return Live;
        }
        internal void Release() { if(Live)Object.Destroy(Live);Live=null; }
    }
}
