using System;
using System.IO;
using System.Windows;
using System.Windows.Input;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Threading.Tasks;
using System.Text.Json;
using Forms=System.Windows.Forms;
using System.Windows.Shapes;
using Path=System.IO.Path;

public partial class Pulse:Window
{
    record Settings(double X,double Y,bool Compact,bool Pinned,bool Absolute,bool Locked=false,bool AllDesktops=true);
    readonly string prefs=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"CodexPulse","settings.json");
    readonly Source source=new();
    readonly DispatcherTimer timer=new(){Interval=TimeSpan.FromSeconds(1)};
    Forms.NotifyIcon? tray;
    Snapshot? data;
    bool allDesktops=true;
    int pinAttempts;
    bool compact,absolute,busy,failed,locked;
    const string Mint="#71F2CB", Violet="#B6A2FF", Muted="#AAB6CB", Amber="#FFBE74";
    static Brush ColorOf(string hex)=>(Brush)new BrushConverter().ConvertFromString(hex)!;
    static TextBlock Label(string text,double size,string color,bool bold=false)=>new(){
        Text=text,FontSize=size,Foreground=ColorOf(color),FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,VerticalAlignment=VerticalAlignment.Center
    };
    static string Duration(TimeSpan d)=>d.TotalDays>=1?$"{(int)d.TotalDays}d {d.Hours}h":
        d.TotalHours>=1?$"{(int)d.TotalHours}h {d.Minutes}m":$"{Math.Max(1,Math.Ceiling(d.TotalMinutes))}m";

    void Meter(Limit l,string accent,DateTimeOffset now)
    {
        bool valid=l.Reset>now;
        var color=!valid?Muted:l.Left<=10?"#FF897F":l.Left<=25?Amber:accent;
        var row=new DockPanel{Margin=new Thickness(0,14,0,7),ToolTip=$"{l.Used:0.#}% used · Resets {l.Reset.LocalDateTime:f}"};
        var number=Label(l.Remaining(now),23,color,true);
        DockPanel.SetDock(number,Dock.Right);
        row.Children.Add(number);
        var names=new StackPanel();
        names.Children.Add(Label(l.Name+" remaining",14,"#F2F5FC",true));
        names.Children.Add(Label(!valid?"Awaiting next snapshot":absolute?$"Resets {l.Reset.LocalDateTime:ddd, h:mm tt}":"Resets in "+Duration(l.Reset-now),12,Muted));
        row.Children.Add(names);
        Rows.Children.Add(row);
        var bar=new Canvas{Width=304,Height=13,ToolTip=row.ToolTip};
        for(int i=0;i<34;i++)
        {
            void Tick(double width,string paint){
                var tick=new Rectangle{Width=width,Height=13,RadiusX=2,RadiusY=2,Fill=ColorOf(paint)};
                Canvas.SetLeft(tick,9*i);
                bar.Children.Add(tick);
            }
            Tick(7,"#343B4B");
            if(valid && l.Left*0.34>i) Tick(7*Math.Min(1,l.Left*0.34-i),color);
        }
        Rows.Children.Add(bar);
        if(l.Minutes==10080 && valid)
        {
            double diff=l.Left-l.Pace(now);
            Pace.Text=Math.Abs(diff)<1?"On track for the weekly reset":
                $"{Math.Abs(diff):0} pts {(diff>0?"under":"over")} weekly usage pace";
            Insight.ToolTip=$"Used {l.Used:0.#}% · {100-l.Pace(now):0.#}% of week elapsed. Based on even usage across seven days.";
            Insight.Visibility=Visibility.Visible;
        }
    }

    void Render()
    {
        var now=DateTimeOffset.Now;
        lastRender=now;
        Rows.Children.Clear();
        Insight.Visibility=Visibility.Collapsed;
        Body.Visibility=TitleRow.Visibility=compact?Visibility.Collapsed:Visibility.Visible;
        Mini.Visibility=compact?Visibility.Visible:Visibility.Collapsed;
        Fold.Content=compact?"\uE70D":"\uE70E";
        Fold.ToolTip=compact?"Expand":"Compact view";
        Pin.Foreground=ColorOf(Topmost?Mint:Muted);
        Pin.ToolTip=Topmost?"Unpin":"Keep on top";
        Plan.Text=string.IsNullOrEmpty(data?.Plan)?"PULSE":data.Plan.ToUpperInvariant();
        Mini.Inlines.Clear();
        if(data is {} s)
        {
            void Add(Limit? limit,string color){
                if(limit==null)return;
                Meter(limit,color,now);
                Mini.Inlines.Add(new System.Windows.Documents.Run(limit.Name.Replace("-hour","h")+" "+limit.Remaining(now)+"   "){Foreground=ColorOf(color)});
            }
            Add(s.Primary,Mint);
            Add(s.Secondary,Violet);
            var age=now-s.At;
            ShowAge(age);
            Status.ToolTip=s.At.LocalDateTime.ToString("f");

        }
        else
        {
            var msg=Label("Run a Codex turn to record your limits.",14,"#EDF1FA",true);
            msg.Margin=new Thickness(0,18,0,4);
            Rows.Children.Add(msg);
            Status.Text=failed?"Unable to read local sessions":"No local limits found";
            Status.ToolTip=null;
            Mini.Text="Waiting for Codex";
            Dot.Fill=ColorOf(Amber);
        }
        Mini.ToolTip="Remaining · "+Status.Text;
        if(tray!=null)tray.Text=data==null?"Waiting for Codex":"Codex Pulse · "+Mini.Text.Trim()+" left";
    }

    void ShowAge(TimeSpan age){
        Status.Text="Snapshot · "+(age.TotalSeconds<1?"just now":age.TotalMinutes<1?$"{(int)age.TotalSeconds}s ago":
            age.TotalHours<1?$"{age.Minutes}m {age.Seconds:00}s ago":Duration(age)+" ago");
        Dot.Fill=ColorOf(age.TotalMinutes>15?Amber:Mint);
        Mini.ToolTip="Remaining · "+Status.Text;
    }
    DateTimeOffset lastRender;
    async Task Update(bool force=false){
        if(busy)return;
        busy=true;
        var old=data;
        var wasFailed=failed;
        try{data=await Task.Run(()=>source.Load(force));failed=false;}
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException){failed=true;data=null;}
        finally{busy=false;}
        var now=DateTimeOffset.Now;
        if(!force && old==data && failed==wasFailed && now.Minute==lastRender.Minute &&
           now-lastRender<TimeSpan.FromMinutes(1) && now>=lastRender &&
           !Crossed(data?.Primary) && !Crossed(data?.Secondary)){
            if(data!=null)ShowAge(now-data.At);
            return;
        }
        bool Crossed(Limit? l)=>l!=null && l.Reset>lastRender && l.Reset<=now;
        lastRender=now;
        Render();
        Clamp();
    }
    void Save(){
        try{
            Directory.CreateDirectory(Path.GetDirectoryName(prefs)!);
            File.WriteAllText(prefs,JsonSerializer.Serialize(new Settings(Left,Top,compact,Topmost,absolute,locked,allDesktops)));
        }catch(Exception ex) when(ex is IOException or UnauthorizedAccessException){}
    }
    void Clamp(){
        UpdateLayout();
        if(!IsVisible || !IsLoaded)return;
        var handle=new System.Windows.Interop.WindowInteropHelper(this).Handle;
        var area=Forms.Screen.FromHandle(handle).WorkingArea;
        var origin=PointToScreen(new Point(0,0));
        var end=PointToScreen(new Point(ActualWidth,ActualHeight));
        var dpi=VisualTreeHelper.GetDpi(this);
        Left+=Fit(origin.X,end.X-origin.X,area.Left,area.Right)/dpi.DpiScaleX;
        Top+=Fit(origin.Y,end.Y-origin.Y,area.Top,area.Bottom)/dpi.DpiScaleY;
    }
    internal static double Fit(double start,double size,double low,double high)=>
        Math.Clamp(start,low,Math.Max(low,high-size))-start;
    void Drag(object sender,MouseButtonEventArgs e){
        if(e.ClickCount==2)Toggle(sender,e);
        else if(!locked && e.LeftButton==MouseButtonState.Pressed){DragMove();Clamp();Save();}
    }
    void Toggle(object sender,RoutedEventArgs e){compact=!compact;Render();Clamp();Save();}
    void PinClick(object sender,RoutedEventArgs e){Topmost=!Topmost;Render();Save();}
    async void Refresh(object sender,RoutedEventArgs e)=>await Update(true);
    void Reveal(){Show();Activate();Clamp();_ = Update();}
    void Options(object sender,RoutedEventArgs e){
        var menu=new ContextMenu();
        void Item(string name,Action act){
            var entry=new MenuItem{Header=name};
            entry.Click+=(_,_)=>act();
            menu.Items.Add(entry);
        }
        Item(locked?"Unlock position":"Lock position",()=>{locked=!locked;Save();});
        var across=new MenuItem{Header="Show on all desktops",IsCheckable=true,
            IsChecked=DesktopPin.Apply(Handle,null)??allDesktops};
        across.Click+=(_,_)=>{
            var desired=across.IsChecked;
            if(DesktopPin.Apply(Handle,desired)==desired){
                allDesktops=desired;
                Save();
            }else{
                MessageBox.Show(this,"Windows could not update desktop pinning. Use Win + Tab and right-click Codex Pulse to change it in Task View.","Codex Pulse");
            }
        };
        menu.Items.Add(across);
        Item(absolute?"Show countdowns":"Show local reset times",()=>{absolute=!absolute;Render();Save();});
        Item("Hide to tray",Hide);
        Item("Quit Codex Pulse",Close);
        menu.IsOpen=true;
    }

    IntPtr Handle=>new System.Windows.Interop.WindowInteropHelper(this).Handle;
    void EnsureDesktopPin(){
        if(IsVisible && allDesktops && pinAttempts>0){
            pinAttempts--;
            if(DesktopPin.Apply(Handle,true)==true)pinAttempts=0;
        }
    }
    public Pulse(){
        InitializeComponent();
        Left=SystemParameters.WorkArea.Right-Width-22;
        Top=SystemParameters.WorkArea.Top+24;
        try{
            if(File.Exists(prefs)&&JsonSerializer.Deserialize<Settings>(File.ReadAllText(prefs)) is {} p)
                (Left,Top,compact,Topmost,absolute,locked,allDesktops)=(p.X,p.Y,p.Compact,p.Pinned,p.Absolute,p.Locked,p.AllDesktops);
        }catch(Exception e) when(e is IOException or JsonException or UnauthorizedAccessException){}
        Render();
        Loaded+=async(_,_)=>{await Update(true);Clamp();};
        KeyDown+=(_,e)=>{
            if(e.Key==Key.F5)_=Update(true);
            if(e.Key==Key.Escape)Hide();
            if(e.Key==Key.C)Toggle(this,e);
        };
        IsVisibleChanged+=(_,_)=>{
            if(IsVisible){
                pinAttempts=5;
                Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle,new Action(EnsureDesktopPin));
            }
        };
        timer.Tick+=async(_,_)=>{if(IsVisible){EnsureDesktopPin();await Update();}};
        Closed+=(_,_)=>{timer.Stop();source.Dispose();tray?.Dispose();};
    }
    void StartTray(){
        var menu=new Forms.ContextMenuStrip();
        menu.Items.Add("Show Codex Pulse",null,(_,_)=>Reveal());
        menu.Items.Add("Refresh",null,(_,_)=>_ = Update(true));
        menu.Items.Add("Quit",null,(_,_)=>Close());
        tray=new Forms.NotifyIcon{Icon=System.Drawing.Icon.ExtractAssociatedIcon(Environment.ProcessPath!)??System.Drawing.SystemIcons.Application,
            Text="Codex Pulse",ContextMenuStrip=menu,Visible=true};
        tray.MouseClick+=(_,e)=>{if(e.Button==Forms.MouseButtons.Left){if(IsVisible)Hide();else Reveal();}};
        timer.Start();
    }
    void Capture(string file){
        Render();
        UpdateLayout(); Card.InvalidateMeasure(); Card.Measure(new Size(344,1000));
        Card.Arrange(new Rect(0,0,344,Card.DesiredSize.Height));
        UpdateLayout();
        var bmp=new RenderTargetBitmap(688,(int)Math.Ceiling(Card.ActualHeight*2),192,192,PixelFormats.Pbgra32);
        bmp.Render(Card);
        var png=new PngBitmapEncoder();
        png.Frames.Add(BitmapFrame.Create(bmp));
        using var stream=File.Create(file);
        png.Save(stream);
    }
    [STAThread] public static int Main(string[] args){
        var app=new Application();
        if(args is ["--pin-status",var raw] && long.TryParse(raw,out var target))
            return DesktopPin.Apply(new IntPtr(target),null) switch{true=>0,false=>1,null=>2};
        if(args is ["--check"]){
            var p=new Pulse();
            var now=DateTimeOffset.Now;
            p.data=new Snapshot(now,"Plus",new Limit(32,300,now.AddMinutes(154)),new Limit(57,10080,now.AddHours(61)));
            p.absolute=false; p.Topmost=true;
            p.compact=false;
            p.Capture("preview.png");
            p=new Pulse{data=p.data,compact=true,Topmost=true};
            p.Capture("compact.png");
            p.compact=false;
            p=new Pulse{compact=false};
            p.Capture("empty.png");
            return Checks.Run()?0:1;
        }
        using var mutex=new System.Threading.Mutex(true,"Local\\CodexPulseWidget",out bool first);
        if(!first)return 0;
        var window=new Pulse();
        window.StartTray();
        return app.Run(window);
    }
}
