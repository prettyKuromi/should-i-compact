using Microsoft.Win32;
using System;
using System.Windows.Forms;

partial class PanelWindow {
    const string StartupName="ShouldICompact";
    const string RunKey=@"Software\Microsoft\Windows\CurrentVersion\Run";
    // Limit startup to the current Windows account and only change our own entry on request.
    ToolStripMenuItem StartupOption(){
        var item=new ToolStripMenuItem(Local("Start at sign-in","登录 Windows 时启动"));
        var command="\""+Application.ExecutablePath+"\"";
        try{
            var saved=Registry.GetValue(@"HKEY_CURRENT_USER\"+RunKey,StartupName,null) as string;
            item.Checked=String.Equals(saved,command,StringComparison.OrdinalIgnoreCase);
            if(!item.Checked && saved!=null){
                item.Enabled=false;
                item.Text=Local("Sign-in launch set for another path","其他路径已设置登录启动");
            }
        }catch(UnauthorizedAccessException){item.Enabled=false;}
        catch(System.Security.SecurityException){item.Enabled=false;}
        item.Click+=delegate{
            try{
                using(var key=Registry.CurrentUser.CreateSubKey(RunKey)){
                    if(item.Checked)key.DeleteValue(StartupName,false);
                    else key.SetValue(StartupName,command,RegistryValueKind.String);
                    item.Checked=!item.Checked;
                }
            }catch(Exception ex){
                MessageBox.Show(ex.Message,Product,MessageBoxButtons.OK,MessageBoxIcon.Warning);
            }
        };
        return item;
    }
}
