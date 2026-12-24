using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Collections.Generic;

// Native UI Automation exposes ARIA current, absent from the Framework wrapper.
class FocusReader {
    [ComImport,Guid("30CBE57D-D9D0-452A-AB13-7AC5AC4825EE"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface UI {
        void Skip0();void Skip1();void Skip2();Element ElementFromHandle(IntPtr hwnd);
        void Skip4();void Skip5();void Skip6();void Skip7();void Skip8();void Skip9();
        void Skip10();void Skip11();void Skip12();void Skip13();void Skip14();void Skip15();void Skip16();
        Cache CreateCacheRequest();void Skip18();void Skip19();
        [return:MarshalAs(UnmanagedType.IUnknown)]object CreatePropertyCondition(int id,[MarshalAs(UnmanagedType.Struct)]object value);
        [return:MarshalAs(UnmanagedType.IUnknown)]object CreatePropertyConditionEx(int id,[MarshalAs(UnmanagedType.Struct)]object value,int flags);
    }
    [ComImport,Guid("D22108AA-8AC5-49A5-837B-37BBB3D7591E"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface Element {
        void Skip0();void Skip1();void Skip2();void Skip3();void Skip4();
        Elements FindAllBuildCache(int scope,[MarshalAs(UnmanagedType.IUnknown)]object condition,Cache cache);
        void Skip6();void Skip7();void Skip8();
        [return:MarshalAs(UnmanagedType.Struct)]object GetCachedPropertyValue(int id);
    }
    [ComImport,Guid("14314595-B4BC-4055-95F2-58F2E42C9855"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface Elements { int Length();Element GetElement(int index); }
    [ComImport,Guid("B32A92B5-BC25-4078-9C08-D7EE95C48E03"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface Cache {void AddProperty(int id);}
    const int Name=30005, ClassName=30012, Aria=30102;
    // Filter by ARIA substring in the provider to avoid transferring every button on each scan.
    public static string Read(IntPtr window=default(IntPtr)){
        var ui=(UI)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("FF48DBA4-60EF-4201-AA87-54103EEF594E")));
        var cache=ui.CreateCacheRequest();
        foreach(var key in new[]{Name,ClassName,Aria})cache.AddProperty(key);
        var condition=ui.CreatePropertyConditionEx(Aria,"current=page",2);
        string selected=null;
        try {
            if(window==IntPtr.Zero)foreach(var p in Process.GetProcessesByName("ChatGPT"))using(p){
                if(p.MainWindowHandle==IntPtr.Zero || !p.MainModule.FileName.Contains("OpenAI.Codex")) continue;
                window=p.MainWindowHandle;break;
            }
            if(window==IntPtr.Zero)return null;
            {
                var root=ui.ElementFromHandle(window);
                try {
                    var items=root.FindAllBuildCache(4,condition,cache);
                    try {
                        int count=items.Length();
                        for(int i=0;i<count;i++){
                            var el=items.GetElement(i);
                            try {
                                var aria=el.GetCachedPropertyValue(Aria) as string;
                                if(aria==null || Array.IndexOf(aria.Split(';'),"current=page")<0)continue;
                                var cls=el.GetCachedPropertyValue(ClassName) as string;
                                if(cls==null || !cls.Contains("sidebar-item"))continue;
                                if(selected!=null)return null;
                                selected=el.GetCachedPropertyValue(Name) as string;
                            } finally {Marshal.ReleaseComObject(el);}
                        }
                    } finally {Marshal.ReleaseComObject(items);}
                } finally {Marshal.ReleaseComObject(root);}
            }
            return selected;
        } finally {
            Marshal.ReleaseComObject(condition);
            Marshal.ReleaseComObject(cache);
            Marshal.ReleaseComObject(ui);
        }
    }
}
