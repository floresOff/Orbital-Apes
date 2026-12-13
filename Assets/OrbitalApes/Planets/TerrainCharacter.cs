using Unity.Mathematics;

namespace OrbitalApes.Planets
{
    // Review references share the same atlas, coordinate frame, masks and mesh builder.
    public enum TerrainStyle { V1Character, R1Smooth, R2Balanced, R2Dramatic, R2Natural }

    internal static partial class TerrainDetail
    {
        readonly struct Controls
        {
            public readonly double Macro, Meso, Surface, Incision, Cliff, Variation;
            public Controls(double macro,double meso,double surface,double incision,double cliff,double variation)
            {
                Macro=macro; Meso=meso; Surface=surface;
                Incision=incision; Cliff=cliff; Variation=variation;
            }
        }

        static readonly Controls Balanced=new(1,1,1,1,1,1);
        static readonly Controls Dramatic=new(1.34,1.29,1.18,1.12,1.32,1.2);
        static readonly Controls Natural=new(.86,.78,.74,.72,.76,.82);
        static readonly double3 Bedding=math.normalize(new double3(.27,.62,-.51));
        static readonly Feature Cirque=new("Elun-Cirque",Shape.Trough,-148.41,9.52,3600,5300,37,-187);
        static readonly Feature Bench=new("Eyra-Bench",Shape.Table,-122.68,-5.56,2250,6900,71,29);

        // Saturate large excursions against both datums. The small-signal gain is one
        // even at low altitude. The mask still locks water and the two shoreline rings.
        static Field Constrain(Field u,Field h)
        {
            if (h.H<=0 || h.H>=PlanetAtlas.MaxHeight) return 0;
            double a=1/h.H,b=1/(PlanetAtlas.MaxHeight-h.H);
            double s=1/math.sqrt(1+u.H*u.H*(1/(Limit*Limit)+a*a+b*b));
            double t=s*s*s;
            return new Field(u.H*s,t*(u.D+h.D*(u.H*u.H*u.H*(a*a*a-b*b*b))));
        }

        // A step has two terraces separated by a finite scarp. A cut is a depression
        // in a limited catchment. Its support is independent of rock and ridge strength.
        static Field Step(Field v,double centre,double steepness) =>
            Field.Ease((v-centre)*steepness+.5);
        static Field Cut(Field drainage,Field catchment,double density) =>
            Step(catchment,.71-.31*density,4)*Field.Ease((.026-drainage*drainage)*45)*density;

        static void Character(Landform kind,double3 p,TerrainStyle style,double control,bool full,
            out Field macro,out Field local,out double rough)
        {
            var c=style==TerrainStyle.R2Dramatic ? Dramatic : style==TerrainStyle.R2Natural ? Natural : Balanced;
            macro=local=0;
            rough=0;
            if (kind==Landform.Water) return;

            // Broad relief and medium-scale forms have distinct origins. Reuse a
            // structural field as exposure so small features form patches, not carpets.
            Field body,exposure;
            double medium, stone;
            double scarp=c.Cliff*(.4+.6*control);
            uint salt=(uint)kind*11+300;
            switch(kind)
            {
                case Landform.Plain:
                    rough=.08; medium=10; stone=.18;
                    body=Belt(p,12700,11,Bedding);
                    exposure=Noise(p,2460,12);
                    macro=body*22+exposure*12+Step(exposure,.46,4)*27;
                    break;
                case Landform.Hills:
                    rough=.28; medium=26; stone=.31;
                    body=Noise(p,13200,21);
                    exposure=Belt(p,1930,22,Elun);
                    macro=body*95+exposure*79+body*exposure*38;
                    break;
                case Landform.Fluvial:
                    rough=.22; medium=16; stone=.26;
                    body=Belt(p,4840,31,Bedding);
                    exposure=Noise(p,1240,32);
                    var flood=body+exposure*.24;
                    macro=body*23+Step(flood,-.19,7*scarp)*22+Step(flood,.21,10*scarp)*32
                        +Bench.Sample(p)-Cut(exposure,body,c.Incision)*13-24;
                    break;
                case Landform.Alpine:
                    rough=1; medium=68; stone=1.17;
                    var axis=math.normalize(math.lerp(Elun,NorthBelt,math.smoothstep(-350000,350000,p.x)));
                    body=Belt(p,12300,42,axis);
                    exposure=Belt(p,3420,41,axis);
                    var spur=Noise(p,1350,43);
                    macro=body*210+Field.Fold(exposure+spur*(.19*c.Variation))*372
                        +Field.Fold(spur+body*.28)*(108*scarp)+Cirque.Sample(p);
                    break;
                case Landform.Old:
                    rough=.45; medium=39; stone=.62;
                    body=Noise(p,10500,51);
                    exposure=Noise(p,2710,52);
                    macro=body*177+exposure*109-body*body*48;
                    break;
                case Landform.Plateau:
                    rough=.27; medium=31; stone=.82;
                    body=Noise(p,15200,61);
                    exposure=Noise(p,2550,62);
                    var beds=body+exposure*(.43*c.Variation);
                    macro=body*71+exposure*46+Step(beds,-.16,6*scarp)*114
                        +Step(beds,.43,9*scarp)*99+Mesa.Sample(p)*(1+exposure*.31)-82;
                    break;
                case Landform.Canyon:
                    rough=.92; medium=61; stone=1.08;
                    body=Noise(p,6500,71);
                    exposure=Belt(p,1320,72,Bedding);
                    var flank=Wall.Sample(p)+East.Sample(p);
                    macro=body*75+flank*(1+exposure*(.41*c.Variation))
                        +Fork.Sample(p)*c.Incision+Step(exposure,.12,7*scarp)*84-47;
                    break;
                case Landform.Badlands:
                    rough=.83; medium=39; stone=1.05;
                    body=Noise(p,9700,82);
                    exposure=Noise(p,1180,81);
                    macro=body*81+Step(exposure+body*.13,.26,7*scarp)*164
                        -Cut(exposure,body,c.Incision)*58;
                    break;
                case Landform.Glacial:
                    rough=.18;
                    // Large southern ice sheet versus confined northern valley ice.
                    double valley=math.smoothstep(-.4,.4,p.y/PlanetAtlas.ReferenceRadius);
                    medium=19+valley*29; stone=.29+valley*.44;
                    body=Noise(p,28100,92);
                    exposure=Belt(p,2640,91,NorthBelt);
                    macro=body*89+exposure*exposure*(151+valley*112)+Ice.Sample(p)*1.23;
                    break;
                case Landform.Volcanic:
                    rough=.76; medium=44; stone=.96;
                    body=Noise(p,4220,101);
                    exposure=Noise(p,1160,102);
                    macro=Vent.Sample(p)*(1+exposure*.23)+body*108+exposure*55
                        +Step(body+exposure*.47,.11,5*scarp)*76-39;
                    break;
                case Landform.Coast:
                    rough=.32; medium=17; stone=.38;
                    body=Noise(p,13900,111);
                    exposure=Noise(p,1340,112);
                    macro=body*27+exposure*12+Step(body+exposure*.37,.38,6*scarp)*117;
                    break;
                default: // Tundra
                    rough=.43; medium=29; stone=.5;
                    body=Noise(p,13500,121);
                    exposure=Belt(p,1350,122,NorthBelt);
                    macro=body*66+Field.Fold(exposure)*93;
                    break;
            }
            rough*=control;
            macro*=c.Macro;
            if (!full || control==0) return;

            var patch=Field.Ease(.52+(body*.64+exposure*.74)*c.Variation);
            var ridge=kind==Landform.Alpine || kind==Landform.Glacial;
            Field mound=ridge ? Belt(p,547,salt,NorthBelt) : Noise(p,747,salt);
            Field ledge=Noise(p,161,salt+1);
            Field meso=mound+ledge*.28;
            if (kind==Landform.Plateau || kind==Landform.Badlands || kind==Landform.Canyon)
            {
                // Outcrops occupy the high side of beds. No rectified ravine on the plateau.
                var shelf=mound+ledge*(.33*c.Variation);
                meso+=Step(shelf,.31,4.7*scarp)*(.64+patch*.82)-.26;
                if (kind!=Landform.Plateau) meso-=Cut(ledge,mound,c.Incision)*.64;
            }
            else if (kind==Landform.Glacial)
                meso+=Field.Fold(ledge*.68+mound)*.91;
            else if (kind==Landform.Alpine || kind==Landform.Volcanic)
                meso+=Field.Fold(mound+ledge*.48)*1.46;
            else if (kind==Landform.Fluvial)
                meso+=Step(mound+ledge*.21,.13,6*scarp)*.86;
            else meso+=Step(mound,.45,4)*.68;

            Field rock=Noise(p,49,salt+2);
            Field grit=Noise(p,9.3,salt+3);
            // Jointed rock on exposed slopes, rounded grain on sheltered surfaces.
            Field stonework=rock*3.35+grit*.43;
            if (stone>.6) stonework+=Step(rock+ledge*.19,.34,3*scarp)*1.93;
            local=(meso*(medium*c.Meso)*(.39+patch*.94)
                +stonework*(stone*c.Surface)*(.50+patch*.94))*control;
        }
    }
}