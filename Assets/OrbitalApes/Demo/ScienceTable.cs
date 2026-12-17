using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using OrbitalApes.Celestial;
using K=OrbitalApes.Celestial.ModuleKind;

namespace OrbitalApes.Demo
{
    // One instrument per profile. Keys are stable, captions can change with the UI.
    public static class ScienceTable
    {
        public static int ChannelCount(K kind)=>kind switch { K.Magnetometer=>6,K.Telescope=>5,_=>3 };

        public static string Channel(K kind,int channel)
        {
            var rule=Experiment.For(kind);
            return channel switch
            {
                0=>rule.Channel+", "+rule.Unit,
                1=>rule.Second,
                2=>rule.Third,
                3 when kind==K.Magnetometer=>"К востоку, мкТл",
                4 when kind==K.Magnetometer=>"К северу, мкТл",
                5 when kind==K.Magnetometer=>"Допуск, мкТл",
                3 when kind==K.Telescope=>"Дальность, м",
                4 when kind==K.Telescope=>"Изменение дальности, м/с",
                _=>throw new ArgumentOutOfRangeException(nameof(channel))
            };
        }

        public static double Value(ScienceReading r,int channel)=>channel switch
        {
            0=>r.value,1=>r.aux,2=>r.third,
            3 when r.kind==K.Magnetometer=>r.eastField,
            4 when r.kind==K.Magnetometer=>r.northField,
            5 when r.kind==K.Magnetometer=>r.ErrorBand,
            3 when r.kind==K.Telescope=>r.range,
            4 when r.kind==K.Telescope=>r.rangeRate,
            _=>throw new ArgumentOutOfRangeException(nameof(channel))
        };

        // Plain text, with tabs between columns, ready to paste into a spreadsheet.
        // Never interpret labels or saved targets as spreadsheet formulas.
        static string Text(string s)
        {
            if(string.IsNullOrEmpty(s))return "";
            string plain=s.Replace('\t',' ').Replace('\r',' ').Replace('\n',' ').Trim();
            return plain.Length>0 && "=+-@".IndexOf(plain[0])>=0?"'"+plain:plain;
        }

        public static string Tsv(IReadOnlyList<ScienceReading> rows,ResearchArchive archive)
        {
            if(rows.Count==0)return "";
            var kind=rows[0].kind;
            int channels=ChannelCount(kind);
            var table=new StringBuilder("Полёт\tAE0, с\tМир\tШирота, °\tДолгота, °\tВысота, м\tМесто\tПрибор\tЦель");
            for(int i=0;i<channels;i++)table.Append('\t').Append(Channel(kind,i));
            table.AppendLine("\tПредел, Па\tГлубина, м\tДоставка\tНаука\tЗаключение");
            var culture=CultureInfo.InvariantCulture;
            void Number(double d)=>table.Append('\t').Append(d.ToString("R",culture));
            foreach(var r in rows)
            {
                var f=archive.Lookup(r.id);
                if(f==null || r.kind!=kind)throw new ArgumentException("Expected a single archived instrument");
                table.Append(r.flight).Append('\t').Append(r.Instant.Total.ToString(culture))
                    .Append('\t').Append(Text(r.name));
                Number(r.latitude);Number(r.longitude);Number(r.altitude);
                table.Append('\t').Append(Text(FieldNotes.Area(r))).Append('\t').Append(PartSpec.Get(kind).Code)
                    .Append('\t').Append(Text(r.targetName));
                bool below=kind==K.VacuumGauge && r.value<1e-6;
                for(int i=0;i<channels;i++)
                {
                    if(i==0 && below || i==2 && r.Physical && (!r.surveyed || r.mode==SiteMode.Water))
                        table.Append('\t');
                    else Number(Value(r,i));
                }
                table.Append(below?"\t0.000001":"\t");
                if(r.Physical && r.mode==SiteMode.Water && r.waterDepth>=0)Number(r.waterDepth);
                else table.Append('\t');
                table.Append('\t').Append(f.Returned?"Возврат":r.Physical?"Паспорт":"Радио")
                    .Append('\t').Append(f.Total).Append('\t')
                    .AppendLine(f.Studied?Text(FieldNotes.Insight(r,f.Material)):"");
            }
            return table.ToString();
        }
    }
}
