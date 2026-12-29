using Glasshouse.Rendering;
using System.Drawing.Imaging;
using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

sealed partial class Widget {
    public void CheckGlassControls(){
        if(!testing)return;
        var savedPrefs=prefs;
        int before=frost.Captures;
        using(var test=new GlassOptions(prefs,face.Scale,PreviewPreferences,fonts,frost,Face.Accent(state.Current()))){
            test.ShowNear(Bounds,Screen.FromControl(this).WorkingArea);
            test.Show();
            AwaitChange(delegate{return !test.Opening;},"settings opening animation");
            test.SetForTest(new GlassStyle(true,100));
            using(var b=test.Snapshot())b.Save("glass-controls.png",ImageFormat.Png);
            var file=Path.Combine(Environment.CurrentDirectory,"test-glass.txt");
            GlassPreferences.Write(file,test.Value);
            var saved=GlassPreferences.Read(file);
            if(!saved.Light || saved.Level!=100)throw new InvalidOperationException("Glass preferences");
            ChangeGlass(saved);
            test.Go(GlassOptions.Tint);test.HandleKey(Keys.Left);
            VerifyMotion(test.Value.Level==99,"slider keyboard");
            test.HandleKey(Keys.Home);
            VerifyMotion(test.Value.Level==0,"slider minimum");
            test.Go(GlassOptions.Small);test.HandleKey(Keys.Space);
            VerifyMotion(test.Value.Percent==75,"small preset");
            test.HandleKey(Keys.Right);VerifyMotion(test.Value.Percent==100,"medium preset");
            test.HandleKey(Keys.Right);VerifyMotion(test.Value.Percent==150,"large preset");
            test.HandleKey(Keys.Tab);test.HandleKey(Keys.Left);
            VerifyMotion(test.Value.Percent==149,"tab reaches the size slider");
            test.HandleKey(Keys.Home);VerifyMotion(test.Value.Percent==75,"size slider minimum");
            test.HandleKey(Keys.End);VerifyMotion(test.Value.Percent==150,"size slider maximum");
            GlassPreferences.Write(file,test.Value);
            VerifyMotion(GlassPreferences.Read(file).Percent==150,"remember size");
            test.HandleKey(Keys.Tab);test.HandleKey(Keys.Space);
            VerifyMotion(test.Value.Auto && test.Value.Level==60 && test.Value.Percent==100,"reset");
            using(var b=test.Snapshot())b.Save("glass-dark.png",ImageFormat.Png);
            VerifyMotion(test.Choices.Limit==0 && test.Choices.Snap && !test.Choices.Reduced,"defaults");
            test.HandleKey(Keys.Control|Keys.Tab);
            using(var b=test.Snapshot())b.Save("motion.png",ImageFormat.Png);
            test.HandleKey(Keys.Tab);test.HandleKey(Keys.Right);
            VerifyMotion(Desktop.Limit==60,"60 cap");
            test.HandleKey(Keys.Right);
            VerifyMotion(Desktop.Limit==30,"30 cap");
            test.HandleKey(Keys.Right);test.Go(GlassOptions.Number);
            test.HandleKey(Keys.D9);test.HandleKey(Keys.D0);test.HandleKey(Keys.Enter);
            VerifyMotion(Desktop.Limit==90 && DisplayFrames.Target(90,60)==60,"custom cap and monitor ceiling");
            using(var b=test.Snapshot())b.Save("custom.png",ImageFormat.Png);
            test.Go(GlassOptions.Speed+1);test.HandleKey(Keys.Right);
            VerifyMotion(test.Choices.Speed==2 && GlassMorph.Speed==2 && test.Opening,"faster glass, shown at once");
            test.Go(GlassOptions.Always);test.HandleKey(Keys.Right);
            VerifyMotion(test.Choices.Marquee==1,"hover only");
            test.Go(GlassOptions.Reduce);test.HandleKey(Keys.Space);
            VerifyMotion(!animateEnabled && !Desktop.Animations,"disable motion");
            test.HandleKey(Keys.Control|Keys.Tab);
            using(var b=test.Snapshot())b.Save("behaviour.png",ImageFormat.Png);
            test.Go(GlassOptions.Lock);test.HandleKey(Keys.Space);
            VerifyMotion(state.@lock,"position lock");
            test.HandleKey(Keys.Tab);test.HandleKey(Keys.Space);
            VerifyMotion(!prefs.Snap,"disable snap");
            test.Go(GlassOptions.Normal);test.HandleKey(Keys.Space);
            VerifyMotion(prefs.Normal && !prefs.Top,"normal");
            test.HandleKey(Keys.Right);VerifyMotion(!prefs.Normal&&!prefs.Top,"desktop");
            test.HandleKey(Keys.Right);VerifyMotion(!prefs.Normal&&prefs.Top,"top");
            test.HandleKey(Keys.Home);
            var scratch=Path.Combine(Environment.CurrentDirectory,"mock","glass.txt");
            test.Choices.Write(scratch);
            var reloaded=Preferences.Read(scratch,state.@lock,state.top);
            VerifyMotion(reloaded.Style.Auto && reloaded.Limit==90 && reloaded.Reduced && !reloaded.Snap && reloaded.Normal,"reload");
            test.Go(GlassOptions.MusicTab);
            test.HandleKey(Keys.Tab);test.HandleKey(Keys.Right);
            VerifyMotion(test.Choices.Manual,"manual follow");
            test.HandleKey(Keys.Tab);test.HandleKey(Keys.Space);
            VerifyMotion(test.Choices.ShowLabel,"opt in to label lookup");
            test.Go(GlassOptions.HideEmpty);test.HandleKey(Keys.Space);
            VerifyMotion(test.Choices.HideEmpty,"hide empty music");
            test.Choices.Write(scratch);
            reloaded=Preferences.Read(scratch,state.@lock,state.top);
            VerifyMotion(reloaded.HideEmpty && reloaded.Manual && reloaded.ShowLabel && reloaded.Marquee==1,"widget choices reload");
            using(var b=test.Snapshot())b.Save("widget-settings.png",ImageFormat.Png);
            test.HandleKey(Keys.Escape);
            PreviewPreferences(savedPrefs);
        }
        if(frost.Captures!=before)throw new InvalidOperationException("Slider reloaded wallpaper");
    }
    public void CheckMenu(){
        if(!testing)return;
        var work=Screen.FromControl(this).WorkingArea;
        MakeMenu();
        VerifyMotion(commands.Count==13 && commands[4].Title=="Auto cycle" && commands[5].Title=="Scroll long text" &&
            commands[6].Title=="Position" && commands[7].Title=="Hide Countdown" && commands[9].Title=="Manage widgets..." &&
            commands[10].Title=="Settings..." && commands[12].Title=="Quit Glasshouse","menu command list");
        bool called=false;
        commands[0].Invoke=delegate{called=true;};
        commands[10].Enabled=false;
        using(var popup=new GlassMenu(commands,fonts,frost,face.Scale,glassStyle,Face.Accent(state.Current()))){
            foreach(var x in new[]{work.Left,work.Right-1})foreach(var y in new[]{work.Top,work.Bottom-1}){
                popup.PositionAt(new Point(x,y),work);
                VerifyMotion(work.Contains(popup.Bounds),"popup edge placement");
            }
            popup.Show();
            AwaitChange(delegate{return !popup.Opening;},"popup opening animation");
            VerifyMotion(popup.Visible,"popup stays open after fade");
            // A real mouse move can select a row during the opening animation.
            popup.HandleKey(Keys.Home);popup.HandleKey(Keys.Up);
            VerifyMotion(popup.Selected==12,"wrap from first to last");
            popup.HandleKey(Keys.Up);
            VerifyMotion(popup.Selected==9,"skip unavailable settings and separator");
            popup.HandleKey(Keys.Home);
            for(int i=0;i<3;i++)popup.HandleKey(Keys.Down);
            VerifyMotion(popup.Selected==4,"skip separator");
            using(var b=popup.Snapshot())b.Save("menu.png",ImageFormat.Png);
            CheckSubmenu(popup,work);
            popup.HandleKey(Keys.Home);popup.HandleKey(Keys.Enter);
            VerifyMotion(called && !popup.Visible,"menu activation");
        }
        OpenMenu(new Point(Left,Top));
        VerifyMotion(menu!=null && menu.Visible,"show popup");
        menu.HandleKey(Keys.Escape);
        VerifyMotion(menu==null,"escape closes popup");
        OpenMenu(new Point(Left,Top));
        var msg=Message.Create(Handle,0x201,IntPtr.Zero,IntPtr.Zero);
        menu.PreFilterMessage(ref msg);
        VerifyMotion(menu==null,"outside click closes popup");
        File.AppendAllText("metrics.txt","Glass menu, command activation, disabled rows, keyboard, Esc, outside click and four screen corners passed"+Environment.NewLine);
    }
}

sealed partial class Widget {
    void CheckSubmenu(GlassMenu popup,Rectangle work){
        var saved=prefs;
        popup.HandleKey(Keys.Right);
        VerifyMotion(popup.Child!=null && popup.Child.Selected==0 && work.Contains(popup.Child.Bounds),"open submenu from keyboard");
        popup.HandleKey(Keys.Space);
        VerifyMotion(prefs.AutoCycle!=saved.AutoCycle && popup.Visible && popup.Child!=null,"switch applies and stays open");
        popup.HandleKey(Keys.Down);
        VerifyMotion(popup.Child.Selected==2,"skip caption");
        popup.HandleKey(Keys.Enter);
        VerifyMotion(prefs.IdleMinutes==1,"choice applies");
        using(var b=popup.Child.Snapshot())b.Save("submenu.png",ImageFormat.Png);
        popup.HandleKey(Keys.Left);
        VerifyMotion(popup.Child==null && popup.Visible && popup.Selected==4,"left returns to the menu");
        popup.Aim(6);
        AwaitChange(delegate{return popup.Child!=null;},"open submenu after a pause");
        popup.Aim(9);
        AwaitChange(delegate{return popup.Child==null;},"close submenu after a pause");
        popup.HandleKey(Keys.P);
        VerifyMotion(popup.Selected==6,"type to select");
        shell.Preview(saved);
    }
    internal void CheckManager(){
        if(!testing)return;
        shell.CheckManager();
        File.AppendAllText("metrics.txt","Submenus, live switches, type to select and widget manager passed"+Environment.NewLine);
    }
    internal void CheckEditor(){
        var sample=Settings.Sample().Current();
        sample.title="Winter break";sample.note="Last day of classes";
        sample.target=Countdown.Epoch(new DateTime(2028,2,29,10,7,32));
        if(!testing)return;
        foreach(float scale in new[]{1f,1.25f,1.5f,2f}){
            using(var edit=new Editor(sample,fonts,Icon,scale,new GlassStyle(scale==1.5f,60),frost,new Size(2000,1600))){
                edit.Location=Screen.PrimaryScreen.WorkingArea.Location;
                edit.Show();edit.Update();Application.DoEvents();
                edit.Exercise((int)(scale*100));
            }
        }
        using(var edit=new Editor(null,fonts,Icon,1,GlassStyle.Default,frost,new Size(980,900))){
            edit.Show();edit.Update();edit.CheckNew();
        }
        using(var dialog=new Editor(sample,fonts,Icon,1.25f,GlassStyle.Default,frost,new Size(1280,800))){
            dialog.Shown+=delegate{dialog.BeginInvoke((MethodInvoker)delegate{dialog.CheckDialog();});};
            VerifyMotion(dialog.ShowDialog()==DialogResult.OK && dialog.Result.Local().Hour==11,"modal edit");
        }
        File.AppendAllText("metrics.txt","Editor: exact, approximate, picker, keyboard, time, title-only edits and new event passed at 100/125/150/200%"+Environment.NewLine);
    }
}
sealed partial class Editor {
    void AssertEditor(bool ok,string name){if(!ok)throw new Exception("Editor: "+name);}
    void Shot(string name){
        Update();
        using(var image=new Bitmap(Width,Height)){
            DrawToBitmap(image,new Rectangle(Point.Empty,Size));image.Save(name+".png",ImageFormat.Png);
        }
    }
    void ClickPart(RectangleF box){
        var e=new MouseEventArgs(MouseButtons.Left,1,Px(Face.P+box.X+box.Width/2),Px(Face.P+box.Y+box.Height/2),0);
        OnMouseDown(e);OnMouseUp(e);
    }
    internal void Exercise(int scale){
        ClickPart(areas[Hour]);
        Shot("editor"+scale);
        AssertEditor(focused==Hour && !title.Focused && !note.Focused,"hour focus");
        AssertEditor(Target()==original.Local(),"initial date");
        title.Text="New name";
        SaveCountdown();
        AssertEditor(Result.target==original.target && Result.start==original.start && Result.title=="New name","preserve exact instant");
        DialogResult=DialogResult.None;
        HandleKey(Keys.D1);HandleKey(Keys.D2);HandleKey(Keys.D0);HandleKey(Keys.D5);HandleKey(Keys.P);
        AssertEditor(hour==12 && minute==5 && focused==Period,"12:05 PM");
        HandleKey(Keys.A);
        AssertEditor(hour==0 && Target().Hour==0,"midnight");
        ClickPart(areas[Date]);HandleKey(Keys.Right);
        if(scale==125)Shot("calendar");
        HandleKey(Keys.Enter);
        AssertEditor(date==new DateTime(2028,3,1),"leap day to March");
        OpenPopup(Date);PopupKey(Keys.Left);PopupKey(Keys.Escape);
        AssertEditor(date.Day==1,"calendar escape");
        ClickPart(areas[Kind]);
        if(scale==125)Shot("dropdown");
        PopupKey(Keys.Down);PopupKey(Keys.Enter);
        AssertEditor(kind==1 && Target().Day==5,"early month");
        ClickPart(areas[Month]);ClickPart(pickers[RowStart+11]);
        AssertEditor(Target().Month==12,"month dropdown");
        for(int i=2;i<7;i++){
            OpenPopup(Kind);Pick(RowStart+i);
            AssertEditor(Target().Hour==12,"approximation "+i);
        }
        OpenPopup(Kind);Pick(RowStart);
        ClickPart(areas[Hour]);ClickPart(areas[Up]);
        AssertEditor(hour==1,"time spinner up");
        ClickPart(areas[Down]);AssertEditor(hour==0,"time spinner down");
        ClickPart(areas[Save]);
        AssertEditor(Result.Local()==new DateTime(2028,3,1,0,5,0),"save exact time");
    }
    internal void CheckDialog(){
        ClickPart(areas[Hour]);
        var key=Message.Create(Handle,0x100,(IntPtr)Keys.Up,IntPtr.Zero);
        PreProcessMessage(ref key);
        ClickPart(areas[Save]);
        if(DialogResult==DialogResult.None)Close();
    }
    internal void CheckNew(){
        SaveCountdown();AssertEditor(Result==null,"blank title");
        title.Text="New event";SaveCountdown();
        AssertEditor(Result!=null && Result.title=="New event","save new");
    }
}
sealed partial class Shell {
    internal void CheckManager(){
        OpenManager();
        var panel=manager;
        if(panel==null || !panel.Visible)throw new Exception("open widget manager");
        OpenManager();
        if(manager!=panel)throw new Exception("one widget manager");
        for(int i=0;i<2;i++)panel.HandleKey(Keys.Tab);
        using(var b=panel.Snapshot())b.Save("manager.png",ImageFormat.Png);
        panel.HandleKey(Keys.Space);
        if(raised==null || beacon==null)throw new Exception("find a widget");
        Lower();
        if(raised!=null || beacon!=null)throw new Exception("restore the layer");
        panel.HandleKey(Keys.Escape);
        if(manager!=null)throw new Exception("close widget manager");
    }
}
