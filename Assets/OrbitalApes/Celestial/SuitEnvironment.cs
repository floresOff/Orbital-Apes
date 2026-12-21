using System;
using OrbitalApes.Coordinates;
using Unity.Mathematics;

namespace OrbitalApes.Celestial
{
    // Venets A retracts this floor before launch. Movement and the camera
    // share its surface. Neither the rocket nor detached stages collide with it.
    public readonly struct CrewWalkway
    {
        public readonly double3 Origin;
        public readonly double3x3 Rack;
        public readonly bool Enabled;

        public CrewWalkway(double3 origin,double3x3 rack)
        {
            Origin=origin;
            Rack=rack;
            Enabled=true;
        }

        // Same datum / extents as Apron in Art/Crew/CadetGear.py.
        // Leave the central opening clear, connect the two side decks
        // and allow a walking return from either end of the channel.
        public double Gap(double3 point)
        {
            if(!Enabled)return double.PositiveInfinity;
            var p=math.mul(math.transpose(Rack),point-Origin);
            double x=math.abs(p.x),y=math.abs(p.y);
            if(x<=3.30 && y<=3.30 && x*x+y*y>=1.215*1.215)return p.z-.02;
            if(x<=1.16 && y>3.30 && y<=8.60)return p.z-.02+(y-3.30)*(1.97/5.30);
            return double.PositiveInfinity;
        }
    }

    // The local worker uses the same primary and epoch as the ship. Coordinates
    // are body-fixed while on the ground, primary-inertial while on a spacewalk.
    public readonly struct SuitEnvironment
    {
        public readonly BodyState World;
        public readonly IContactSurface Ground;
        public readonly double3 Cabin,Door,Out,Up,Side,Axis,Velocity,Spin;
        public readonly bool Space,Pad;
        public readonly CrewWalkway Walkway;
        public readonly double HullLength;
        public double Radius=>World.Body.Radius;
        public double3 Ledge=>Door+Out*.39;
        public double3 AtPort=>Ledge+Up*.04;
        public double3 Seat=>Cabin-Out*.105-Axis*.486;
        public double3 DoorVelocity(double3 point)=>Velocity+math.cross(Spin,point-Cabin);

        public SuitEnvironment(BodyState world,IContactSurface ground,double3 cabin,double3 outward,
            double3 axis,double3 speed,double3 spin,double hullLength,bool pad,bool space,CrewWalkway walkway=default)
        {
            World=world;
            Ground=ground;
            Space=space;
            Pad=pad;
            Walkway=Pad && !Space?walkway:default;
            Cabin=cabin;
            Axis=math.normalize(axis);
            Up=Space?Axis:math.normalize(cabin);
            Out=Tangent(outward,Up);
            Side=math.cross(Up,Out);
            Door=cabin+Out*.93-Up*.51;
            HullLength=math.max(1.05,hullLength);
            Spin=spin;
            Velocity=speed;
        }

        public static double3 Tangent(double3 direction,double3 up)
        {
            var v=direction-up*math.dot(direction,up);
            if(math.lengthsq(v)<1e-14)
                v=math.cross(math.abs(up.y)<.9?new double3(0,1,0):new double3(0,0,1),up);
            return math.normalize(v);
        }

        public double3 InBody(double3 position)=>Space?math.mul(math.transpose(World.Rotation.Axes),position):position;
        public double3 Inertial(double3 position)=>Space?position:math.mul(World.Rotation.Axes,position);
        public Cartesian Relative(double3 position,double3 velocity)
        {
            var p=Inertial(position);
            return new Cartesian(p,Space?velocity:math.cross(World.Rotation.Spin,p)+Inertial(velocity));
        }

        // Reuse the physical floor of separated hardware, including the spaceport
        // apron. Never repurpose the flight collider island just to walk nearby.
        public double Gap(double3 point,out bool water)
        {
            double gap=LooseSection.GapAt(Ground,Radius,point,out water);
            if(!water)return Walkway.Enabled?math.min(gap,Walkway.Gap(point)):gap;
            double bed=Ground is ISeabed bottom?bottom.BedHeight(math.normalize(point)):double.NegativeInfinity;
            // Keep the head above still water. Known shallow beds support the boots.
            return gap+math.clamp(-bed,0,.49);
        }

        public double3 Footing(double3 point,out bool wet)=>point-math.normalize(point)*Gap(point,out wet);
        public double3 LadderTop=>Ledge+Out*.34;

        public double3 LadderEnd(out bool wet)
        {
            var line=LadderTop;
            return Footing(line,out wet);
        }

        public double3 FromHull(double3 boots)
        {
            var chest=boots+Up*.46;
            var centre=Cabin+Axis*math.clamp(math.dot(chest-Cabin,Axis),-HullLength,.42);
            return chest-centre;
        }
    }

    public readonly struct SuitInput
    {
        public readonly double X,Z,Y;
        public readonly bool Sprint,Low,Brake;
        public SuitInput(double x,double z,double y=0,bool sprint=false,bool low=false,bool brake=false)
        {
            X=math.clamp(x,-1,1);
            Z=math.clamp(z,-1,1);
            Y=math.clamp(y,-1,1);
            Sprint=sprint;Low=low;Brake=brake;
        }
    }
}
