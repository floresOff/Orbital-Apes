using System;
using System.IO;
using UnityEngine;

namespace OrbitalApes.Celestial
{
    // One bank for complete workspaces (including parked hardware), one
    // for reusable branches. A damaged draft never disables other missions.
    [Serializable]
    public struct ProgramDesign
    {
        [SerializeField] string data,title;
        public string Data=>data;
        public string Title=>title;
        public bool Present=>data!=null && (data.Length!=0 || !string.IsNullOrEmpty(title));

        public ProgramDesign(string json,string name)
        {
            data=json??"";
            title=SpaceProgram.ValidName(name)?name:"Без названия";
        }
    }

    public sealed partial class SpaceProgram
    {
        public const int DesignSlots=5;
        const int Capacity=DesignSlots*2;

        static int LibraryIndex(int index,bool branch)
        {
            if((uint)index>=DesignSlots)throw new ArgumentOutOfRangeException(nameof(index));
            return index+(branch?DesignSlots:0);
        }

        public ProgramDesign Design(int index,bool branch=false)
        {
            int pos=LibraryIndex(index,branch);
            return record.library?.Length==Capacity?record.library[pos]:default;
        }

        // Old entries used a GUID-scoped preference key. Only the elected
        // programme may import its own entries. Do not write during preview.
        // On the next commit the library travels with the account.
        public void ImportDesigns(Func<int,bool,ProgramDesign> read)
        {
            if(!record.legacyShelf)return;
            var target=new ProgramDesign[Capacity];
            for(int i=0;i<Capacity;i++)target[i]=read(i%DesignSlots,i>=DesignSlots);
            record.library=target;
            record.legacyShelf=false;
        }

        static void ValidateLibrary(Record r,bool beforeBalance)
        {
            int count=r.library?.Length??0;
            if(beforeBalance)
            {
                if(r.legacyShelf || count!=0)throw new InvalidDataException("Mixed draft versions");
                r.legacyShelf=true;
            }
            if(count!=0 && (count!=Capacity || r.legacyShelf))
                throw new InvalidDataException("Invalid design library");
        }

        public bool SaveDesign(int index,string title,string encoded,bool branch=false)
        {
            if((uint)index>=DesignSlots || !ValidName(title) || record.legacyShelf)
            {
                Error="Проверь имя и ячейку чертежа.";
                return false;
            }
            try
            {
                if(branch)VehicleWorkshop.ReadBranch(encoded);
                else VehicleDrawing.Decode(encoded);
            }
            catch(Exception e) when(e is FormatException or ArgumentException)
            {
                Error="Проверь схему и соединения деталей.";
                return false;
            }
            var saved=Design(index,branch);
            if(saved.Present && saved.Data==encoded && saved.Title==title)
            {
                // Check the writer even for a repeated Ctrl+S. A stale
                // editor must not claim another process's file is current.
                try {if(Ready && SameGeneration()){Error=null;return true;}}
                catch(Exception e) when(e is IOException or UnauthorizedAccessException or ArgumentException) {}
                Error="Сохранение изменилось. Перезагрузи программу.";
                return false;
            }
            var next=Begin();
            next.library=record.library?.Length==Capacity?(ProgramDesign[])record.library.Clone():new ProgramDesign[Capacity];
            next.library[LibraryIndex(index,branch)]=new ProgramDesign(encoded,title);
            return Commit(next);
        }
    }
}
