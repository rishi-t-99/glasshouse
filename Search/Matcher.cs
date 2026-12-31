using System;
using System.Collections.Generic;
using System.Globalization;

namespace Glasshouse.Search {

enum MediaKind : byte {None,Image,Video,Audio,Document}

// Lets words such as "videos" or "photos" stand for a type of file.
static class Media {
    static readonly Dictionary<string,MediaKind> types=Table(
        "jpg jpeg jfif png gif webp heic heif avif bmp tif tiff svg ico raw cr2 cr3 nef arw dng psd",
        "mp4 mkv mov avi wmv webm m4v mpg mpeg flv 3gp mts m2ts ogv",
        "mp3 flac wav m4a aac ogg opus wma aiff alac mid",
        "pdf doc docx odt rtf txt md ppt pptx odp xls xlsx ods csv epub");
    static readonly Dictionary<string,MediaKind> names=Table(
        "image images photo photos picture pictures pic pics","video videos movie movies film films clip clips",
        "audio song songs music","document documents doc docs");
    static Dictionary<string,MediaKind> Table(params string[] lists){
        var table=new Dictionary<string,MediaKind>(StringComparer.OrdinalIgnoreCase);
        for(int i=0;i<lists.Length;i++)foreach(string item in lists[i].Split(' '))table[item]=(MediaKind)(i+1);
        return table;
    }
    public static MediaKind Of(string name){
        int dot=name.LastIndexOf('.');MediaKind kind;
        return dot>0 && name.Length-dot<=6 && types.TryGetValue(name.Substring(dot+1),out kind)?kind:MediaKind.None;
    }
    public static MediaKind Named(string word){MediaKind kind;return names.TryGetValue(word,out kind)?kind:MediaKind.None;}
}

// Scores a name against the typed words. Everything here is pure and runs on
// a worker thread, so it can be checked without a window or a disk.
static class Matcher {
    static readonly char[] fold=MakeFold();
    static char[] MakeFold(){
        var table=new char[65536];
        for(int i=0;i<table.Length;i++)table[i]=Char.ToLowerInvariant((char)i);
        return table;
    }
    public static string[] Words(string query){
        var list=new List<string>();
        foreach(string part in query.Split(new[]{' ','\t'},StringSplitOptions.RemoveEmptyEntries)){
            var letters=part.ToCharArray();
            for(int i=0;i<letters.Length;i++)letters[i]=fold[letters[i]];
            list.Add(new string(letters));
        }
        return list.ToArray();
    }
    // Which letters and digits a name contains, one bit each. Most names are
    // ruled out by this single comparison without looking at the text.
    public static ulong Letters(string name){
        ulong bits=0;
        for(int i=0;i<name.Length;i++){
            char c=fold[name[i]];
            bits|=1UL<<(c>='a'&&c<='z'?c-'a':c>='0'&&c<='9'?26+c-'0':36+(c%28));
        }
        return bits;
    }
    public static bool IsShortcut(string name){
        return name.Length>4 && (name.EndsWith(".lnk",StringComparison.OrdinalIgnoreCase) || name.EndsWith(".url",StringComparison.OrdinalIgnoreCase));
    }
    // Files that programs keep for themselves. Typing the ending asks for them.
    static readonly HashSet<string> support=new HashSet<string>(StringComparer.OrdinalIgnoreCase){
        "ini","dll","cfg","dat","log","tmp","bak","sys","pdb","manifest","cache"};
    public static bool IsSupport(string name,string[] words){
        int dot=name.LastIndexOf('.');
        if(dot<=0 || !support.Contains(name.Substring(dot+1)))return false;
        string ending=name.Substring(dot+1);
        foreach(string word in words)if(String.Equals(word.TrimStart('.'),ending,StringComparison.OrdinalIgnoreCase) || word.EndsWith("."+ending,StringComparison.OrdinalIgnoreCase))return false;
        return true;
    }
    static bool Starts(string name,int i){
        if(i==0)return true;
        char before=name[i-1],here=name[i];
        if(!Char.IsLetterOrDigit(before))return Char.IsLetterOrDigit(here);
        return Char.IsUpper(here) && Char.IsLower(before) || Char.IsDigit(here)!=Char.IsDigit(before);
    }
    static bool At(string name,int i,string word){
        if(i+word.Length>name.Length)return false;
        for(int n=0;n<word.Length;n++)if(fold[name[i+n]]!=word[n])return false;
        return true;
    }
    // 100 whole name, 85 beginning, 68 start of a word, 60 initials, 40 inside.
    public static int Word(string name,string word,int stem){
        int best=0;char first=word[0];
        for(int i=0;i+word.Length<=name.Length;i++){
            if(fold[name[i]]!=first || !At(name,i,word))continue;
            if(i==0)return word.Length==name.Length || word.Length==stem?100:85;
            if(Starts(name,i))best=Math.Max(best,68);
            else if(word.Length>1)best=Math.Max(best,40);
        }
        if(best<60 && word.Length>1 && Initials(name,word))best=60;
        return best;
    }
    static bool Initials(string name,string word){
        int n=0;
        for(int i=0;i<name.Length && n<word.Length;i++)
            if(Starts(name,i)){
                if(fold[name[i]]==word[n])n++;
                else if(n==0)continue;
                else return false;
            }
        return n==word.Length;
    }
    // One wrong, missing, extra or swapped letter, compared with the start of each word.
    static bool Typo(string name,string word){
        if(word.Length<4)return false;
        for(int i=0;i<name.Length;i++)
            if(Starts(name,i) && fold[name[i]]==word[0] && Near(name,i,word))return true;
        return false;
    }
    static bool Near(string name,int from,string word){
        int i=0;
        while(i<word.Length && from+i<name.Length && fold[name[from+i]]==word[i])i++;
        if(i==word.Length)return true;
        return Tail(name,from+i+1,word,i+1) || Tail(name,from+i,word,i+1) || Tail(name,from+i+1,word,i) ||
            i+1<word.Length && from+i+1<name.Length && fold[name[from+i]]==word[i+1] && fold[name[from+i+1]]==word[i] &&
            Tail(name,from+i+2,word,i+2);
    }
    static bool Tail(string name,int at,string word,int i){
        if(at+word.Length-i>name.Length)return false;
        for(;i<word.Length;i++,at++)if(fold[name[at]]!=word[i])return false;
        return true;
    }
    // Every word has to match somewhere. A word may name the folder instead,
    // so "glasshouse readme" finds the right one among many.
    public static int Score(string name,string folder,string[] words,bool fuzzy,MediaKind[] asked=null,MediaKind kind=MediaKind.None){
        if(words.Length==0)return 0;
        int dot=name.LastIndexOf('.'),stem=dot>0?dot:name.Length,total=0;
        bool own=false;
        for(int n=0;n<words.Length;n++){
            string word=words[n];
            int score=Word(name,word,stem);
            if(score<45 && kind!=MediaKind.None && asked!=null && asked[n]==kind)score=45;
            if(score==0 && fuzzy && Typo(name,word))score=28;
            if(score>0)own=true;
            else if(folder!=null && words.Length>1 && Word(folder,word,folder.Length)>=60)score=22;
            if(score==0)return 0;
            total+=score;
        }
        return own?total/words.Length:0;
    }
}

// Small sums typed into the bar. Returns null when the text is not a sum.
sealed class Calculator {
    readonly string text;int at;bool operated;
    Calculator(string value){text=value;}
    public static string Solve(string query){
        string clean=query.Trim().TrimEnd('=').Replace('×','*').Replace('÷','/').Replace('−','-');
        if(clean.Length==0 || clean.Length>120)return null;
        foreach(char c in clean)if("0123456789.+-*/^%() ".IndexOf(c)<0)return null;
        try{
            var sum=new Calculator(clean);
            double value=sum.Add(0);sum.Space();
            if(sum.at!=clean.Length || !sum.operated || Double.IsNaN(value) || Double.IsInfinity(value))return null;
            if(value==0)value=0;
            return Math.Round(value,Math.Abs(value)<1e4?10:4).ToString("#,0.##########",CultureInfo.InvariantCulture);
        }catch(FormatException){return null;}
    }
    void Space(){while(at<text.Length && text[at]==' ')at++;}
    bool Take(char c){Space();if(at<text.Length && text[at]==c){at++;return true;}return false;}
    double Add(int depth){
        if(depth>40)throw new FormatException();
        double v=Times(depth);
        while(true){
            if(Take('+')){operated=true;v+=Times(depth);}
            else if(Take('-')){operated=true;v-=Times(depth);}
            else return v;
        }
    }
    double Times(int depth){
        double v=Sign(depth);
        while(true){
            if(Take('*')){operated=true;v*=Sign(depth);}
            else if(Take('/')){operated=true;v/=Sign(depth);}
            else return v;
        }
    }
    double Sign(int depth){
        if(depth>40)throw new FormatException();
        if(Take('-'))return -Sign(depth+1);
        double v=Unit(depth);
        while(Take('%')){operated=true;v/=100;}
        if(Take('^')){operated=true;v=Math.Pow(v,Sign(depth+1));}
        return v;
    }
    double Unit(int depth){
        if(Take('(')){double v=Add(depth+1);if(!Take(')'))throw new FormatException();return v;}
        Space();int start=at;
        while(at<text.Length && (Char.IsDigit(text[at]) || text[at]=='.'))at++;
        double n;
        if(!Double.TryParse(text.Substring(start,at-start),NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out n))throw new FormatException();
        return n;
    }
}
}
