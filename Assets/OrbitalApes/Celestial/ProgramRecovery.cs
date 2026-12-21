using System;
using System.IO;
using System.Text;

namespace OrbitalApes.Celestial
{
    public sealed partial class SpaceProgram
    {
        // The backup and the independent research log must belong to this
        // directory's programme, even when the main envelope is unreadable.
        static void RememberOwner(string file,string id)
        {
            string owner=file+".owner";
            if(File.Exists(owner))
            {
                if(File.ReadAllText(owner,Utf8)!=id)throw new IOException("Foreign programme");
                return;
            }
            string temp=owner+".tmp";
            WriteThrough(temp,id);
            File.Move(temp,owner);
        }

        // A valid envelope from another catalogue or a future format is
        // protected. Recovery is deliberately limited to torn / missing writes.
        static string Damage(string file)
        {
            if(!File.Exists(file))return "missing";
            byte[] data=File.ReadAllBytes(file);
            try
            {
                string line=Utf8.GetString(data);
                if(line.Length>65 && line[64]==' ' && CelestialSystem.Hash(line.Substring(65))==line.Substring(0,64))
                    return null;
            }
            catch(DecoderFallbackException) { }
            return CelestialSystem.Hash(Convert.ToBase64String(data));
        }

        public sealed class PreviousGeneration
        {
            readonly string file,revision,damage,backup;
            readonly int slot;
            public readonly string Name;
            public readonly long Balance,Launches,Sequence;
            public readonly int Observations;
            public readonly bool Missing;

            internal PreviousGeneration(SpaceProgram copy,string fingerprint)
            {
                file=copy.file;revision=copy.record.revision;slot=copy.Slot;
                damage=fingerprint;backup=copy.digest;
                Name=copy.Name;Balance=copy.Balance;Launches=copy.Launches;Sequence=copy.Sequence;
                Observations=copy.Fund.Archive.Items.Count;Missing=damage=="missing";
            }

            // Revalidate after confirmation, under the same lock as normal
            // saves. The science journal is never rolled back or replay-paid.
            public bool Restore()
            {
                try
                {
                    using var guard=new FileStream(file+".lock",FileMode.OpenOrCreate,FileAccess.Write,FileShare.None);
                    if(Damage(file)!=damage)return false;
                    var copy=ReadBackup(file,slot,revision);
                    if(copy.digest!=backup || copy.Fund.Archive.Items.Count!=Observations ||
                       copy.Balance!=Balance || !copy.Ready)return false;
                    var next=copy.Begin();
                    next.sequence=checked(copy.Sequence+2);
                    next.minimumIncome=copy.Fund.Total;
                    CheckBook(next);
                    string json=UnityEngine.JsonUtility.ToJson(next);
                    string line=CelestialSystem.Hash(json)+" "+json;
                    // Validate the actual new envelope before publication.
                    var test=Decode(file,slot,revision,line);
                    if(!test.Ready || test.Balance!=Balance)return false;
                    string temp=file+".repair";
                    WriteThrough(temp,line);
                    if(Damage(file)!=damage)return false;
                    if(Missing)File.Move(temp,file);
                    else File.Replace(temp,file,file+".damaged."+Guid.NewGuid().ToString("N"));
                    return true;
                }
                catch(Exception e) when(LoadError(e)){return false;}
            }
        }

        static bool LoadError(Exception e)=>e is ArgumentException or IOException or
            InvalidDataException or UnauthorizedAccessException or OverflowException or FormatException;

        static SpaceProgram ReadBackup(string file,int slot,string revision)
        {
            var copy=Decode(file,slot,revision,File.ReadAllText(file+".bak",Utf8));
            if(File.ReadAllText(file+".owner",Utf8)!=copy.record.id)
                throw new InvalidDataException("Backup does not belong to this slot");
            return copy;
        }

        public static PreviousGeneration Previous(string root,int slot,string revision)
        {
            try
            {
                string file=Location(root,slot);
                if(!File.Exists(file+".bak") || !File.Exists(file+".owner"))return null;
                string state=Damage(file);
                if(state==null)return null;
                var copy=ReadBackup(file,slot,revision);
                return copy.Ready?new PreviousGeneration(copy,state):null;
            }
            catch(Exception e) when(LoadError(e)){return null;}
        }
    }
}
