using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Text;

namespace DoHConfigurator
{
    internal static class Wire
    {
        public static bool Endpoint(string text)
        {
            Uri u;
            return Uri.TryCreate(text, UriKind.Absolute, out u) && u.Scheme == "https"
                && u.UserInfo == "" && u.Fragment == "" && u.Port > 0 && text.Length <= 2048
                && text.IndexOfAny(new [] {'"', ' ', '\t', '\n', '\r', '\\'}) < 0;
        }

        public static bool ManualIp(string endpoint,string ip)
        {
            if(!Endpoint(endpoint)) return false;
            if(string.IsNullOrEmpty(ip)) return true;
            IPAddress a,host;
            if(!IPAddress.TryParse(ip,out a) || a.ToString()!=ip || a.GetAddressBytes().Length!=4 ||
                a.GetAddressBytes()[0]==0 || a.GetAddressBytes()[0]>=224) return false;
            return !IPAddress.TryParse(new Uri(endpoint).DnsSafeHost,out host) || host.Equals(a);
        }

        public static bool Public(string text)
        {
            IPAddress ip;
            if (!IPAddress.TryParse(text, out ip)) return false;
            byte[] a = ip.GetAddressBytes();
            if (a.Length == 16)
                return (a[0] & 224) == 32 && !(a[0]==32 && a[1]==1 && a[2]==13 && a[3]==184);
            return a[0]!=0 && a[0]!=10 && a[0]!=127 && a[0]<224
                && !(a[0]==100 && a[1]>=64 && a[1]<=127)
                && !(a[0]==169 && a[1]==254) && !(a[0]==172 && a[1]>=16 && a[1]<=31)
                && !(a[0]==192 && (a[1]==168 || (a[1]==0 && (a[2]==0 || a[2]==2))))
                && !(a[0]==198 && (a[1]==18 || a[1]==19 || (a[1]==51 && a[2]==100)))
                && !(a[0]==203 && a[1]==0 && a[2]==113);
        }

        static void Require(bool condition, string message = "Повреждён пакет DNS")
        {
            if (!condition) throw new InvalidDataException(message);
        }

        static int Word(byte[] data, ref int p)
        {
            Require(p+2<=data.Length);
            int n = data[p]*256 + data[p+1];
            p+=2;
            return n;
        }

        static string Name(byte[] data, ref int p)
        {
            var s = new StringBuilder();
            int cursor=p, after=-1;
            for (int hops=0;hops<160;hops++)
            {
                Require(cursor<data.Length);
                int n=data[cursor++];
                if(n==0)
                {
                    p=after<0 ? cursor : after;
                    return s.ToString().ToLowerInvariant();
                }
                if(n>=192)
                {
                    Require(cursor<data.Length);
                    int to=(n-192)*256+data[cursor++];
                    Require(to>=12 && to<cursor-2);
                    if(after<0) after=cursor;
                    cursor=to;
                    continue;
                }
                Require(n<=63 && cursor+n<=data.Length);
                if(s.Length>0) s.Append('.');
                for(int i=0;i<n;i++)
                {
                    byte c=data[cursor++];
                    Require(c>32 && c<127 && c!=46);
                    s.Append((char)c);
                }
                Require(s.Length<=253);
            }
            throw new InvalidDataException("Цикл DNS");
        }

        public static List<string> Parse(byte[] data, byte[] query)
        {
            int p=0,q=0;
            Require(Word(data,ref p)==Word(query,ref q),"Не совпал ID");
            int flags=Word(data,ref p);
            Require((flags & 0xfa0f)==0x8000, "DNS flags / RCODE " + (flags & 15));
            Require(Word(data,ref p)==1);
            int count=Word(data,ref p);
            int rest=Word(data,ref p)+Word(data,ref p);
            q=12;
            string host=Name(query,ref q);
            int type=Word(query,ref q);
            Require(Name(data,ref p)==host && Word(data,ref p)==type && Word(data,ref p)==1,"Ответ на другой вопрос");
            var aliases=new Dictionary<string,string>();
            var addresses=new Dictionary<string,List<string>>();
            for(int i=0;i<count+rest;i++)
            {
                string owner=Name(data,ref p);
                int t=Word(data,ref p),cl=Word(data,ref p);
                Require(p+4<=data.Length);
                if(t==41) Require(data[p]==0);
                p+=4;
                int size=Word(data,ref p),end=p+size;
                Require(end<=data.Length);
                if(i<count && cl==1 && t==5)
                {
                    Require(!aliases.ContainsKey(owner) && !addresses.ContainsKey(owner));
                    aliases.Add(owner,Name(data,ref p));
                    Require(p==end);
                }
                else if(i<count && cl==1 && t==type)
                {
                    Require(size==(type==1?4:16) && !aliases.ContainsKey(owner));
                    var bytes=new byte[size];
                    Buffer.BlockCopy(data,p,bytes,0,size);
                    if(!addresses.ContainsKey(owner)) addresses.Add(owner,new List<string>());
                    addresses[owner].Add(new IPAddress(bytes).ToString());
                }
                p=end;
            }
            Require(p==data.Length);
            for(int i=0;aliases.ContainsKey(host);i++)
            {
                Require(i<16,"Цикл CNAME");
                host=aliases[host];
            }
            return addresses.ContainsKey(host)?addresses[host]:new List<string>();
        }
    }
}
