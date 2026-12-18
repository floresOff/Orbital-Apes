using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;

namespace OrbitalApes.Celestial
{
    // Private to a programme. A file on its own does not make a photograph
    // discoverable. Only a packet on the vessel or a delivered record can.
    public sealed class PhotoStore
    {
        public const int Maximum=5*1024*1024;
        readonly string root;
        readonly Dictionary<string,byte[]> memory;
        public string Error {get;private set;}
        internal PhotoStore(string log)
        {
            if(log==null)memory=new Dictionary<string,byte[]>();
            else root=log+".frames";
        }

        static string Hash(byte[] bytes)
        {
            using var sha=SHA256.Create();
            return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-","").ToLowerInvariant();
        }

        internal static bool ValidDigest(string hash)
        {
            if(hash==null || hash.Length!=64)return false;
            foreach(char c in hash)if(!(c>='0' && c<='9' || c>='a' && c<='f'))return false;
            return true;
        }

        // Check the SOF dimensions before handing a damaged external file to
        // the decoder. Unity writes an eight-bit SOF0 JPEG.
        static bool Header(byte[] jpg,int width,int height)
        {
            int n=jpg?.Length??0;
            if(n<15 || n>Maximum || jpg[0]!=255 || jpg[1]!=216 || jpg[n-2]!=255 || jpg[n-1]!=217)return false;
            int Word(int i)=>(jpg[i]<<8)+jpg[i+1];
            for(int i=2;i+4<n;)
            {
                if(jpg[i++]!=255)return false;
                while(i<n && jpg[i]==255)i++;
                if(i+3>=n)return false;
                int marker=jpg[i++],len=Word(i);
                if(len<2 || i+len>=n)return false;
                if(marker==192 || marker==194)
                    return len>=8 && jpg[i+2]==8 && Word(i+3)==height && Word(i+5)==width;
                if(marker==218)return false;
                i+=len;
            }
            return false;
        }

        internal bool Store(PhotoPlate frame,byte[] jpeg)
        {
            Error=null;
            if(!Header(jpeg,frame.width,frame.height)){Error="Неверный формат кадра";return false;}
            string hash=Hash(jpeg);
            frame.digest=hash;
            frame.bytes=jpeg.Length;
            if(memory!=null)
            {
                if(!memory.ContainsKey(hash))memory.Add(hash,(byte[])jpeg.Clone());
                return true;
            }
            string destination=Path.Combine(root,hash+".jpg");
            try
            {
                Directory.CreateDirectory(root);
                if(File.Exists(destination))return Read(frame)!=null;
                string writing=destination+"."+Guid.NewGuid().ToString("N")+".tmp";
                try
                {
                    using(var stream=new FileStream(writing,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                    {
                        stream.Write(jpeg,0,jpeg.Length);
                        stream.Flush(true);
                    }
                    File.Move(writing,destination);
                }
                finally{if(File.Exists(writing))File.Delete(writing);}
                return true;
            }
            catch(Exception e)when(e is IOException or UnauthorizedAccessException)
            {
                Error="Нет доступа к хранилищу снимков";
                return false;
            }
        }

        public byte[] Read(PhotoPlate frame)
        {
            Error=null;
            if(frame!=null && ValidDigest(frame.digest) && frame.bytes>0 && frame.bytes<=Maximum)
            {
                try
                {
                    byte[] image=null;
                    if(memory!=null)memory.TryGetValue(frame.digest,out image);
                    else
                    {
                        string path=Path.Combine(root,frame.digest+".jpg");
                        if(File.Exists(path))using(var stream=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read))
                        {
                            if(stream.Length==frame.bytes)
                            {
                                image=new byte[frame.bytes];
                                for(int i=0;i<image.Length;)
                                {
                                    int n=stream.Read(image,i,image.Length-i);
                                    if(n==0)throw new EndOfStreamException();
                                    i+=n;
                                }
                            }
                        }
                    }
                    if(image?.Length==frame.bytes && Header(image,frame.width,frame.height) && Hash(image)==frame.digest)
                        return memory==null?image:(byte[])image.Clone();
                }
                catch(Exception e)when(e is IOException or UnauthorizedAccessException)
                {
                    Error="Не удалось прочитать файл снимка";
                    return null;
                }
            }
            Error="Снимок отсутствует или повреждён";
            return null;
        }
    }
}
