using System;
using System.Collections.Generic;
using Unity.Mathematics;
using UnityEngine;

namespace OrbitalApes.Planets
{
    public enum LODPreset { Low, Balanced, High }

    [Serializable]
    public struct LODSettings
    {
        public int maxLevel, maxActive, maxPending, maxUploads, memoryMiB;
        public float splitPixels, mergePixels, generationMs, uploadMs;
        [Min(0)] public float heightMargin;

        public static LODSettings Preset(LODPreset preset) => preset switch
        {
            LODPreset.Low => new LODSettings(7, 150, 8, 2, 8, 4, 2, .65f, .55f),
            LODPreset.High => new LODSettings(13, 420, 32, 6, 24, 1, .5f, 2, 1.5f),
            _ => new LODSettings(11, 288, 16, 4, 16, 2, 1, 1.25f, 1)
        };

        LODSettings(int depth, int active, int pending, int uploads, int memory,
                    float split, float merge, float generate, float upload)
        {
            maxLevel = depth;
            maxActive = active;
            maxPending = pending;
            maxUploads = uploads;
            memoryMiB = memory;
            splitPixels = split;
            mergePixels = merge;
            generationMs = generate;
            uploadMs = upload;
            heightMargin = 0;
        }

        public void Validate()
        {
            if ((uint)maxLevel > 16 || maxActive < 6 || maxActive > 4096 ||
                maxPending < 4 || maxPending > 256 || maxUploads < 1 || memoryMiB < 1 ||
                !(splitPixels > mergePixels && mergePixels > 0) || !(generationMs > 0 && uploadMs > 0) ||
                !(heightMargin >= 0)) throw new ArgumentOutOfRangeException(nameof(LODSettings));
        }
    }

    public readonly struct LODView
    {
        public readonly double3 Eye, CubeEye, Prediction;
        public readonly int Reach;
        readonly double3 forward, right, up;
        readonly double vertical, horizontal, yScale, xScale;
        public readonly double Pixels;

        public LODView(double3 eye, double3 forward, double3 up, double fov, int height, double aspect, int reach=0, double3 prediction=default)
        {
            Eye = eye;
            Reach=reach;
            Prediction=prediction;
            CubeEye=eye/math.max(1e-12,math.cmax(math.abs(eye)));
            this.forward = math.normalize(forward);
            right = math.normalize(math.cross(up, this.forward));
            this.up = math.cross(this.forward, right);
            vertical = math.tan(math.radians(fov * .5));
            horizontal = vertical * aspect;
            yScale = math.sqrt(1 + vertical * vertical);
            xScale = math.sqrt(1 + horizontal * horizontal);
            Pixels = height / (2 * vertical);
        }

        internal double Alignment(double3 centre) => math.saturate(math.dot(math.normalizesafe(centre-Eye),forward));

        // Every point of the occluded patch must be beyond the tangent cone of
        // the inscribed sphere. Expand both bounds for possible displacement.
        public bool Visible(double3 centre, double bound, double radius, double inner, double margin)
        {
            var delta = centre - Eye;
            double z = math.dot(delta,forward);
            bound += margin;
            if (z < -bound || math.abs(math.dot(delta,right)) > z*horizontal + bound*xScale ||
                math.abs(math.dot(delta,up)) > z*vertical + bound*yScale) return false;
            double d2 = math.lengthsq(Eye);
            if (inner <= 0 || d2 <= inner*inner) return true;
            double outer = radius + margin;
            double minDot = inner*inner - math.sqrt((d2-inner*inner)*(outer*outer-inner*inner));
            return math.dot(Eye,centre) + math.sqrt(d2)*bound >= minDot;
        }
    }

    public enum NodePhase { Leaf, Branch, SplitRequested, MergeRequested, Generating, Ready, Releasing }

    public sealed class QuadtreeNode
    {
        public readonly ChunkKey Key;
        public readonly QuadtreeNode Parent;
        public QuadtreeNode[] Children { get; internal set; }
        public readonly double3 Centre;
        public readonly double Bound, Error, ErrorCeiling;
        readonly bool detailed;
        readonly double mountain;
        internal bool Forecast;
        readonly double lateral;
        readonly double3 cubeCentre;
        public bool Leaf => Children == null;
        public bool Visible { get; internal set; }
        public double Pixels { get; internal set; }
        public NodePhase Phase { get; internal set; }
        internal bool Required;
        internal readonly ChunkKey[] Adjacent = new ChunkKey[4];

        internal QuadtreeNode(ChunkKey key, QuadtreeNode parent, double r, int n, PlanetAtlas atlas)
        {
            Key = key;
            Parent = parent;
            Centre = key.Patch.Direction64(1,1,2)*r;
            Bound = math.sqrt(2d)*r/key.Side + 256*BoundarySampler.Tick(r);
            // Diagonal chord sagitta, first-order estimate for a smooth sphere.
            double width = (double)n*key.Side;
            Error = r/(width*width);
            if (atlas)
            {
                var direction = Centre/r;
                atlas.Range(direction, math.sqrt(2d)/key.Side, out double lo, out double hi);
                detailed=atlas.Extra>0 && hi>0;
                lateral=math.sqrt(2d)*r/key.Side;
                cubeCentre=direction/math.cmax(math.abs(direction));
                // Any stitched fan edge spans <= two cells. Radial interpolation
                // stays inside the height envelope plus the chord deficit.
                ErrorCeiling=hi-lo+8*(r+hi)/(width*width)+256*BoundarySampler.Tick(r);
                Centre = direction*(r+(lo+hi)*.5);
                Bound += (hi-lo)*.5 + hi*math.sqrt(2d)/key.Side;
                // Screen error is a heuristic, not the conservative culling bound.
                double footprint = 2*r/width;
                double ratio = footprint/(r*Math.PI/PlanetAtlas.Height);
                Error += .065*(hi-lo)*math.min(1,ratio*ratio);
                if (detailed)
                    Error+=atlas.Intensity*TerrainDetail.Estimate(footprint,atlas.Mode);
                district=atlas.HasVenets && math.distance(direction,VenetsRelief.Up)*r<2200+lateral;
                outerOffset = hi;
                // Sample canonical curvature once per candidate node, never per frame.
                if(detailed && key.Level>=5 && key.Level<=13){
                    var a=key.Patch;
                    double z=atlas.At(direction).Elevation;
                    double bend=math.abs(atlas.At(a.Direction64(0,0,2)).Elevation+
                        atlas.At(a.Direction64(2,2,2)).Elevation-2*z);
                    mountain=math.saturate(math.max((z-260)/1450,bend/680));
                    if(district)mountain=math.max(mountain,.62);
                }
            }
            for (int i=0;i<4;i++) Adjacent[i] = key.Neighbour((ChunkEdge)i);
        }

        readonly double outerOffset;
        readonly bool district;

        public double ScreenError(LODView view, double radius,double clearance=0)
        {
            double distance = math.max(math.length(view.Eye)-radius-outerOffset, math.distance(view.Eye,Centre)-Bound);
            if (detailed)
            {
                // A vertical relief envelope can engulf many tiny patches.
                // Keep the lateral separation for ranking the nearest leaf.
                var dir=math.normalize(Centre);
                distance=math.max(distance,math.length(view.Eye-dir*math.dot(view.Eye,dir))-lateral);
                if (Key.Level>=3)
                {
                    // Constrain the fine refinement footprint, not visibility.
                    // Cube distance stays meaningful on reversed edges and at corners.
                    double ring=math.cmax(math.abs(view.CubeEye-cubeCentre))*(.5*Key.Side);
                    double score=Error*view.Pixels/math.max(math.max(.01,clearance*.65),distance);
                    // The site contains metre-scale roads and rooted vegetation even across the bay.
                    double span=district && Key.Level<=13 ? 3.25 : .94;
                    if(view.Reach>0 && Key.Level<=13 && distance<90000){
                        double facing=view.Alignment(Centre);
                        double limb=1-math.saturate(math.abs(math.dot(dir,math.normalizesafe(Centre-view.Eye)))*2);
                        double importance=(.17+.83*mountain)*(.3+.7*limb)*facing*facing;
                        double reach=(view.Reach==1?.8:view.Reach==2?2.45:3.85)*importance;
                        span+=reach;
                        score*=1+reach*.6;
                        if(math.lengthsq(view.Prediction)>0){
                            double3 p=view.Eye+view.Prediction;
                            double ahead=math.cmax(math.abs(p/math.cmax(math.abs(p))-cubeCentre))*(.5*Key.Side);
                            ring=math.min(ring,ahead*1.28);
                        }
                    }
                    return math.min(score,3.8*math.pow(span/math.max(.05,ring),4));
                }
            }
            return Error * view.Pixels / math.max(.01, distance);
        }

        // Rank the patch under the observer first during a cold teleport.
        // Screen-facing patches get a secondary boost. No change to SSE or visibility.
        internal double Priority(LODView view)
        {
            if (!detailed) return Pixels;
            double ring=math.cmax(math.abs(view.CubeEye-cubeCentre))*(.5*Key.Side);
            double forward=view.Alignment(Centre);
            return Pixels*(Forecast?.38:1)*(1+forward*forward+(ring<=.5 ? 5 : 0));
        }

        public bool WantsSplit(LODSettings settings) =>
            Key.Level < settings.maxLevel && (Visible || Forecast) && Pixels > settings.splitPixels;

        public bool WantsMerge(LODSettings settings) =>
            Key.Level >= settings.maxLevel || (!Visible && !Forecast) || Pixels < settings.mergePixels;
    }

    // Only the committed topology lives here. No reference to scenes or renderers.
    public sealed class PlanetQuadtree
    {
        readonly Dictionary<ChunkKey,QuadtreeNode> nodes = new();
        public readonly double Radius;
        public readonly int Cells;
        public int Leaves { get; private set; }
        public Dictionary<ChunkKey,QuadtreeNode>.ValueCollection Nodes => nodes.Values;
        public QuadtreeNode Find(ChunkKey key) => nodes.TryGetValue(key, out var n) ? n : null;

        readonly PlanetAtlas atlas;

        public PlanetQuadtree(double radius, int cells, PlanetAtlas atlas = null)
        {
            this.atlas = atlas;
            if (atlas) atlas.Prepare();
            Radius = radius;
            Cells = cells;
            for (int f=0;f<6;f++)
            {
                var key = new ChunkKey((CubeFace)f,0,0,0);
                nodes.Add(key,new QuadtreeNode(key,null,radius,cells,atlas));
            }
            Leaves = 6;
        }

        public void Evaluate(LODView view, double margin)
        {
            double outer = Radius+(atlas ? PlanetAtlas.MaxHeight : 0);
            double inner = Radius*(1-8d/(Cells*Cells)) - margin - 256*BoundarySampler.Tick(Radius);
            double clearance=atlas && atlas.Extra>0 && math.lengthsq(view.Eye)>0 ?
                math.length(view.Eye)-Radius-atlas.Elevation(math.normalize(view.Eye)) : 0;
            foreach (var node in nodes.Values)
            {
                node.Required=false;
                node.Visible = view.Visible(node.Centre,node.Bound,outer,inner,margin);
                // Predicted coverage only requests work. Visibility always comes from the current eye.
                node.Forecast = !node.Visible && node.Key.Level<14 && view.Reach>0 &&
                    math.lengthsq(view.Prediction)>1 && view.Alignment(node.Centre)>.12 &&
                    math.distance(view.Eye+view.Prediction,node.Centre)<node.Bound+math.length(view.Prediction)*1.5;
                node.Pixels = node.ScreenError(view,Radius,clearance);
            }
        }

        // Mark the transitive 2:1 support before ranking any merges. A culled
        // prerequisite may itself need another coarse neighbour to remain split.
        public void ProtectSupport(QuadtreeNode node)
        {
            if (node==null || node.Required) return;
            node.Required=true;
            if (node.Parent==null) return;
            ProtectSupport(node.Parent);
            foreach (var key in node.Adjacent) ProtectSupport(Find(key.Parent));
        }

        // A missing same-level key adjacent to a leaf means exactly one coarser level.
        public int StitchMask(QuadtreeNode node)
        {
            int mask = 0;
            for (int i=0;i<4;i++)
                if (!nodes.ContainsKey(node.Adjacent[i])) mask |= 1<<i;
            return mask;
        }

        public QuadtreeNode Prerequisite(QuadtreeNode node)
        {
            foreach (var key in node.Adjacent)
                if (!nodes.ContainsKey(key)) return Prerequisite(nodes[key.Parent]);
            return node;
        }

        public bool CanMerge(QuadtreeNode node)
        {
            if (node.Leaf) return false;
            foreach (var child in node.Children)
            {
                if (!child.Leaf) return false;
                foreach (var key in child.Adjacent)
                    if (nodes.TryGetValue(key,out var adjacent) && !adjacent.Leaf) return false;
            }
            return true;
        }

        public void Split(QuadtreeNode node)
        {
            if (Find(node.Key) != node || !node.Leaf || Prerequisite(node) != node || node.Key.Level >= 20)
                throw new InvalidOperationException("Unbalanced split");
            node.Children = new QuadtreeNode[4];
            for (int i=0;i<4;i++)
            {
                var key = node.Key.Child(i);
                var child = new QuadtreeNode(key,node,Radius,Cells,atlas);
                node.Children[i] = child;
                nodes.Add(key,child);
            }
            node.Phase = NodePhase.Branch;
            Leaves += 3;
        }

        public void Merge(QuadtreeNode node)
        {
            if (Find(node.Key) != node || !CanMerge(node)) throw new InvalidOperationException("Unbalanced merge");
            foreach (var child in node.Children)
            {
                child.Phase = NodePhase.Releasing;
                nodes.Remove(child.Key);
            }
            node.Children = null;
            node.Phase = NodePhase.Leaf;
            Leaves -= 3;
        }
    }
}
