using System.Collections.Generic;

namespace OrbitalApes.Planets
{
    // The port places rigid structures at surveyed heights as soon as the
    // scene opens. Seed only the necessary 2:1 topology before the first
    // upload. The regular atlas sampler and stitch patterns build every leaf.
    internal static class VenetsFootprint
    {
        static readonly ChunkKey[] requests=Locate();

        static ChunkKey[] Locate()
        {
            var parents=new List<ChunkKey>(32);
            void Include(int x,int z,int level)
            {
                var point=VenetsRelief.Up*PlanetAtlas.ReferenceRadius+
                    VenetsRelief.Basis.c0*x+VenetsRelief.Basis.c2*z;
                var parent=ChunkKey.Locate(point,level,out _).Parent;
                if(!parents.Contains(parent))parents.Add(parent);
            }

            // Prioritise the assembly yard and launch island. A sample is
            // needed per parent (about 580 m at L12), not per vertex.
            Include(0,0,13);
            Include(69,-23,14); // Service lane across the assembly cut.
            Include(174,67,13); // Narrowest foundation, at launch control.
            Include(316,344,12);
            for(int z=-450;z<=450;z+=450)
                for(int x=-450;x<=450;x+=450)
                    Include(x,z,12);
            // The bay and the wooded ridge need the coarser support used
            // by the distant stands. Leave all further work to screen error.
            for(int z=-900;z<=2100;z+=1000)
                for(int x=-1500;x<=1500;x+=1000)
                    Include(x,z,11);
            return parents.ToArray();
        }

        static ChunkKey Limit(ChunkKey key,int depth)
        {
            while(key.Level>=depth)key=key.Parent;
            return key;
        }

        static bool Refine(PlanetQuadtree tree,ChunkKey key,int capacity)
        {
            var node=tree.Find(key);
            if(node==null)
            {
                if(!Refine(tree,key.Parent,capacity))return false;
                node=tree.Find(key);
            }
            while(node.Leaf)
            {
                if(tree.Leaves+3>capacity)return false;
                tree.Split(tree.Prerequisite(node));
            }
            return true;
        }

        internal static void Seed(PlanetQuadtree tree,int depth,int capacity)
        {
            if(depth<=0)return;
            foreach(var key in requests)
                if(!Refine(tree,Limit(key,depth),capacity))break;
        }

        internal static bool Ready(PlanetQuadtree tree,int depth)
        {
            if(depth<=0)return true;
            foreach(var key in requests)
                if(tree.Find(Limit(key,depth))?.Leaf!=false)return false;
            return true;
        }

        internal static void Retain(PlanetQuadtree tree,int depth)
        {
            if(depth<=0)return;
            foreach(var key in requests)
                tree.ProtectSupport(tree.Find(Limit(key,depth)));
        }
    }
}
