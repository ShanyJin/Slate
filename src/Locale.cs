using System;
using System.IO;

static class Locale {
    static readonly string file=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"SlatePanel","language.txt");
    static volatile bool english;
    static Locale(){
#if !TEST_BUILD
        try{english=File.ReadAllText(file)=="en";}catch(IOException){}catch(UnauthorizedAccessException){}
#endif
    }
    public static string T(string zh,string en){return english?en:zh;}
    public static void Select(string code,bool save){
        if(code!="en"&&code!="zh-CN")return;
        english=code=="en";
#if !TEST_BUILD
        if(save)Machine.Try(()=>{
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            if(!File.Exists(file)||File.ReadAllText(file)!=code)File.WriteAllText(file,code);
        });
#endif
    }
}
