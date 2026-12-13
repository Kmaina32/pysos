using Microsoft.UI;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.UI;
using System.Diagnostics;
using System.Collections.ObjectModel;
using System.Management;
using System.ServiceProcess;
using System.IO;
using System.Globalization;
using System.Runtime.InteropServices;
using WinRT.Interop;

namespace MatrixWinUI;

public sealed partial class MainWindow : Window
{
    private decimal _stored;
    private string? _operation;
    private bool _newEntry = true;
    private TextBlock? _display;
    private TextBlock? _expression;
    private Grid? _calculatorLayout;
    private StackPanel? _calculatorIntro;
    private Border? _calculatorPanel;
    private ListView? _toolList;
    private TextBlock? _toolStatus;
    private DispatcherQueueTimer? _performanceTimer;
    private (ulong Idle, ulong Kernel, ulong User)? _lastCpu;
    private TextBlock? _cpuValue;
    private TextBlock? _memoryValue;
    private TextBlock? _diskValue;
    private Grid? _overviewCardsGrid;
    private readonly List<Border> _overviewCards = [];
    private string _page = "overview";

    public MainWindow()
    {
        InitializeComponent();
        ExtendsContentIntoTitleBar = false;
        Navigation.SelectedItem = Navigation.MenuItems[0];
        ShowPage("overview");
    }

    private void Navigation_SelectionChanged(NavigationView sender, NavigationViewSelectionChangedEventArgs args)
    {
        if (args.SelectedItem is NavigationViewItem item && item.Tag is string page) ShowPage(page);
    }

    private void ShowPage(string key)
    {
        _performanceTimer?.Stop(); _performanceTimer=null;
        _page = key;
        PageHost.Children.Clear();
        var titles = new Dictionary<string,(string Title,string Subtitle)>
        {
            ["overview"]=("Overview","A clear view of your Windows PC"), ["calculator"]=("Calculator","Everyday calculations"),
            ["processes"]=("Processes","Review running applications and background tasks"), ["performance"]=("Performance","Live system resource usage"),
            ["devices"]=("Devices","Hardware and device status"), ["events"]=("Event log","Recent Windows system events"), ["services"]=("Services","Inspect and control Windows services"),
            ["system"]=("System information","Specifications for this PC"), ["update"]=("Windows Update","Review available updates"), ["settings"]=("Preferences","Personalize Matrix")
        };
        var metadata = titles.TryGetValue(key, out var selectedPage) ? selectedPage : (Title:"Overview", Subtitle:"A clear view of your Windows PC");
        PageTitle.Text = metadata.Title;
        PageSubtitle.Text = metadata.Subtitle;
        if (key == "calculator") BuildCalculator();
        else if (key == "overview") BuildOverview();
        else if (key == "performance") BuildPerformance();
        else if (key == "processes") BuildProcesses();
        else if (key == "devices") BuildDevices();
        else if (key == "events") BuildEvents();
        else if (key == "services") BuildServices();
        else if (key == "system") BuildSystemInfo();
        else if (key == "settings") BuildSettings();
        else if (key == "update") BuildUpdates();
        else BuildToolLanding(key, titles[key].Subtitle);
    }

    private void BuildOverview()
    {
        var scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        var stack = new StackPanel { Spacing = 18, MaxWidth = 1100, HorizontalAlignment = HorizontalAlignment.Left };
        scroll.Content = stack; PageHost.Children.Add(scroll);
        var hero = Card(); hero.Padding = new Thickness(24); hero.Background = new SolidColorBrush(Color.FromArgb(255, 22, 39, 31));
        var heroStack = new StackPanel { Spacing = 8 };
        heroStack.Children.Add(Label("YOUR WINDOWS WORKSPACE", 11, true, "#70D99B"));
        heroStack.Children.Add(Label("Everything you need, in one place.", 26, true, "#F2F7F4"));
        heroStack.Children.Add(Label("A focused set of everyday tools designed for your PC.", 14, false, "#A4B1BB")); hero.Child = heroStack; stack.Children.Add(hero);
        var grid = new Grid(); _overviewCardsGrid=grid; _overviewCards.Clear();
        for (int i=0;i<3;i++) grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        string[] cards = ["Calculator","Windows tools","System overview"];
        string[] desc = ["Fast calculations with keyboard support.","Manage processes, services and updates.",Environment.OSVersion.VersionString];
        string[] glyphs = ["&#xE8EF;","&#xE713;","&#xE950;"];
        for(int i=0;i<3;i++) { var c=Card(); _overviewCards.Add(c); c.Margin=new Thickness(0,0,14,0); c.Padding=new Thickness(18); var s=new StackPanel{Spacing=9}; s.Children.Add(Label(cards[i],17,true,"#E8EEF2")); s.Children.Add(Label(desc[i],13,false,"#A4B1BB")); c.Child=s; Grid.SetColumn(c,i); grid.Children.Add(c); }
        stack.Children.Add(grid);
        stack.Children.Add(Label("TOOLS BUILT INTO MATRIX",12,true,"#83919A"));
        var row = new StackPanel { Orientation=Orientation.Horizontal, Spacing=8 };
        foreach(var p in new[]{("Processes","processes"),("Performance","performance"),("Devices","devices"),("Services","services"),("System information","system")}) { var b=new Button{Content=p.Item1,Tag=p.Item2}; b.Click+=QuickNavigate; row.Children.Add(b); }
        stack.Children.Add(row);
        ApplyOverviewLayout(PageHost.ActualWidth);
    }

    private void BuildToolLanding(string key, string description)
    {
        var stack=new StackPanel { Spacing=16, MaxWidth=1000, HorizontalAlignment=HorizontalAlignment.Left };
        var card=Card(); card.Padding=new Thickness(22); var inside=new StackPanel{Spacing=12};
        inside.Children.Add(Label(description,16,true,"#E8EEF2"));
        inside.Children.Add(Label("This tool runs inside Matrix and uses Windows system APIs.",13,false,"#A4B1BB"));
        inside.Children.Add(Label("The WinUI 3 shell is being prepared. The current Matrix release remains available while its system tool pages are migrated.",13,false,"#71808A"));
        if(key=="system") { inside.Children.Add(Label("Windows  " + Environment.OSVersion,13,false,"#DCE5EA")); inside.Children.Add(Label("Machine  " + Environment.MachineName,13,false,"#DCE5EA")); inside.Children.Add(Label("Architecture  " + RuntimeInformation.OSArchitecture,13,false,"#DCE5EA")); }
        card.Child=inside; stack.Children.Add(card); PageHost.Children.Add(stack);
    }

    private void BuildProcesses()
    {
        var stack = ToolLayout("Review running processes and close a task when needed.");
        _toolList = new ListView { SelectionMode=ListViewSelectionMode.Single, MaxHeight=520 };
        var actions=new StackPanel{Orientation=Orientation.Horizontal,Spacing=8}; var refresh=new Button{Content="Refresh processes"}; refresh.Click+=async(_,_)=>await RefreshProcesses(); var end=new Button{Content="End task",IsEnabled=false}; end.Click+=async(_,_)=>await EndSelectedProcess(); _toolList.SelectionChanged+=(_,_)=>end.IsEnabled=_toolList.SelectedItem is FrameworkElement; actions.Children.Add(refresh);actions.Children.Add(end);stack.Children.Add(actions);stack.Children.Add(_toolList); _toolStatus=Label("Reading process list…",12,false,"#A4B1BB");stack.Children.Add(_toolStatus); _=RefreshProcesses();
    }
    private async Task RefreshProcesses()
    {
        if(_toolList is null)return; try { var rows=await Task.Run(()=>Process.GetProcesses().Select(p=>{try{return (p.Id,p.ProcessName,p.WorkingSet64);}catch{return(p.Id,p.ProcessName,0L);}}).OrderByDescending(x=>x.Item3).Take(250).ToArray()); _toolList.Items.Clear(); foreach(var p in rows){var item=Label($"{p.ProcessName}    PID {p.Id}    {FormatBytes(p.Item3)}",13,false,"#DCE5EA");item.Tag=p.Id;_toolList.Items.Add(item);} if(_toolStatus is not null)_toolStatus.Text=$"{rows.Length} processes shown • refresh to update"; } catch(Exception ex){if(_toolStatus is not null)_toolStatus.Text=ex.Message;}
    }
    private async Task EndSelectedProcess()
    {
        if(_toolList?.SelectedItem is not TextBlock item||item.Tag is not int pid)return;
        if(pid is 0 or 4||new[]{"System","Registry","smss","csrss","wininit","services","lsass","winlogon"}.Contains(item.Text.Split("    ")[0],StringComparer.OrdinalIgnoreCase)){if(_toolStatus is not null)_toolStatus.Text="This protected Windows process cannot be ended here.";return;}
        var dialog=new ContentDialog{XamlRoot=Root.XamlRoot,Title="End this task?",Content=$"This will stop {item.Text.Split("    ")[0]} and any child processes. Unsaved work in the app may be lost.",PrimaryButtonText="End task",CloseButtonText="Cancel",DefaultButton=ContentDialogButton.Close}; if(await dialog.ShowAsync()!=ContentDialogResult.Primary)return;
        try{Process.GetProcessById(pid).Kill(true);if(_toolStatus is not null)_toolStatus.Text=$"Task {pid} ended.";await RefreshProcesses();}catch(Exception ex){if(_toolStatus is not null)_toolStatus.Text=$"Could not end task: {ex.Message}";}
    }

    private void BuildPerformance()
    {
        var stack=ToolLayout("Live processor, memory and system drive readings. Sampled every two seconds.");var cards=new Grid();for(int i=0;i<3;i++)cards.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});
        string[] names=["Processor","Memory in use","System drive"];TextBlock[] outputs=new TextBlock[3];
        for(int i=0;i<3;i++){var c=Card();c.Padding=new Thickness(18);c.Margin=new Thickness(0,0,12,0);var s=new StackPanel{Spacing=10};s.Children.Add(Label(names[i],13,false,"#A4B1BB"));outputs[i]=Label("—",25,true,"#E8EEF2");s.Children.Add(outputs[i]);c.Child=s;Grid.SetColumn(c,i);cards.Children.Add(c);}
        _cpuValue=outputs[0];_memoryValue=outputs[1];_diskValue=outputs[2];stack.Children.Add(cards);_toolStatus=Label("Collecting live readings…",12,false,"#71808A");stack.Children.Add(_toolStatus);RefreshPerformance();_performanceTimer=DispatcherQueue.CreateTimer();_performanceTimer.Interval=TimeSpan.FromSeconds(2);_performanceTimer.Tick+=(_,_)=>RefreshPerformance();_performanceTimer.Start();
    }
    private async void RefreshPerformance()
    {
        try { var data=await Task.Run(()=>{GlobalMemoryStatusEx(out var mem);var drive=new DriveInfo(Path.GetPathRoot(Environment.GetFolderPath(Environment.SpecialFolder.System))!);ReadSystemTimes(out var idle,out var kernel,out var user);return(mem.TotalPhys,mem.AvailPhys,drive.TotalSize,drive.AvailableFreeSpace,idle,kernel,user);});
            double cpu=0;if(_lastCpu is{} prior){var total=(data.kernel-prior.Kernel)+(data.user-prior.User);var busy=total-(data.idle-prior.Idle);if(total>0)cpu=Math.Clamp(100d*busy/total,0,100);} _lastCpu=(data.idle,data.kernel,data.user);
            if(_cpuValue is not null)_cpuValue.Text=$"{cpu:0}%";if(_memoryValue is not null)_memoryValue.Text=$"{100d*(data.TotalPhys-data.AvailPhys)/Math.Max(1d,data.TotalPhys):0}%";if(_diskValue is not null)_diskValue.Text=$"{100d*(data.TotalSize-data.AvailableFreeSpace)/Math.Max(1d,data.TotalSize):0}%";if(_toolStatus is not null)_toolStatus.Text=$"Memory {FormatBytes((long)data.TotalPhys)} total • System drive {FormatBytes(data.AvailableFreeSpace)} free of {FormatBytes(data.TotalSize)}";
        }catch(Exception ex){if(_toolStatus is not null)_toolStatus.Text=ex.Message;}
    }
    private void BuildDevices()=>BuildListTool("Windows device inventory", "SELECT Name, Manufacturer, Status FROM Win32_PnPEntity", "Devices", "Unable to query device inventory.");
    private void BuildListTool(string title,string query,string kind,string error)
    {
        var stack=ToolLayout(title);var refresh=new Button{Content="Refresh"};refresh.Click+=(_,_)=>LoadWmiList(query,kind);stack.Children.Add(refresh);_toolList=new ListView{MaxHeight=570};stack.Children.Add(_toolList);_toolStatus=Label("Reading Windows inventory…",12,false,"#A4B1BB");stack.Children.Add(_toolStatus);LoadWmiList(query,kind);
    }
    private async void LoadWmiList(string query,string kind)
    {
        if(_toolList is null)return;try{var rows=await Task.Run(()=>{var result=new List<string>();using var searcher=new ManagementObjectSearcher(query);foreach(ManagementObject row in searcher.Get()){var name=Convert.ToString(row["Name"])??"Unknown";var manufacturer=Convert.ToString(row["Manufacturer"]);var status=Convert.ToString(row["Status"]);result.Add(string.Join("    •    ",new[]{name,manufacturer,status}.Where(v=>!string.IsNullOrWhiteSpace(v))));}return result.OrderBy(x=>x).Take(500).ToArray();});_toolList.Items.Clear();foreach(var row in rows)_toolList.Items.Add(Label(row,13,false,"#DCE5EA"));if(_toolStatus is not null)_toolStatus.Text=$"{rows.Length} {kind.ToLowerInvariant()} found.";}catch(Exception ex){if(_toolStatus is not null)_toolStatus.Text=ex.Message;}
    }

    private void BuildEvents()
    {
        var stack=ToolLayout("Recent Application, System and Setup events from Windows event logs.");var refresh=new Button{Content="Refresh events"};refresh.Click+=async(_,_)=>await RefreshEvents();stack.Children.Add(refresh);_toolList=new ListView{MaxHeight=570};stack.Children.Add(_toolList);_toolStatus=Label("Reading recent events…",12,false,"#A4B1BB");stack.Children.Add(_toolStatus);_=RefreshEvents();
    }
    private async Task RefreshEvents()
    {
        if(_toolList is null)return;try{var rows=await Task.Run(()=>new[]{"Application","System","Setup"}.SelectMany(name=>{try{using var log=new EventLog(name);return log.Entries.Cast<EventLogEntry>().Reverse().Take(35).Select(e=>$"{e.TimeGenerated:g}    {e.EntryType}    {e.Source}    ID {e.InstanceId}: {e.Message}").ToArray();}catch{return Array.Empty<string>();}}).OrderByDescending(x=>x).Take(100).ToArray());_toolList.Items.Clear();foreach(var row in rows)_toolList.Items.Add(Label(row,12,false,"#DCE5EA"));if(_toolStatus is not null)_toolStatus.Text=$"{rows.Length} recent events. Some event sources require administrator access.";}catch(Exception ex){if(_toolStatus is not null)_toolStatus.Text=ex.Message;}
    }

    private void BuildServices()
    {
        var stack=ToolLayout("Inspect Windows services. Start, stop or restart a service with an explicit confirmation.");_toolList=new ListView{MaxHeight=530};stack.Children.Add(_toolList);var buttons=new StackPanel{Orientation=Orientation.Horizontal,Spacing=8};foreach(var action in new[]{"Start","Stop","Restart"}){var b=new Button{Content=action};b.Click+=async(_,_)=>await ServiceAction(action);buttons.Children.Add(b);}var refresh=new Button{Content="Refresh"};refresh.Click+=(_,_)=>RefreshServices();buttons.Children.Add(refresh);stack.Children.Add(buttons);_toolStatus=Label("Reading services…",12,false,"#A4B1BB");stack.Children.Add(_toolStatus);RefreshServices();
    }
    private void RefreshServices(){if(_toolList is null)return;try{var services=ServiceController.GetServices().OrderBy(s=>s.DisplayName).ToArray();_toolList.Items.Clear();foreach(var service in services){var text=Label($"{service.DisplayName}    {service.Status}",13,false,"#DCE5EA");text.Tag=service.ServiceName;_toolList.Items.Add(text);}if(_toolStatus is not null)_toolStatus.Text=$"{services.Length} services available. Select a service to act on it.";}catch(Exception ex){if(_toolStatus is not null)_toolStatus.Text=ex.Message;}}
    private async Task ServiceAction(string action)
    {
        if(_toolList?.SelectedItem is not TextBlock selected||selected.Tag is not string name){if(_toolStatus is not null)_toolStatus.Text="Select a service first.";return;}var dialog=new ContentDialog{XamlRoot=Root.XamlRoot,Title=$"{action} service?",Content=$"{action} the Windows service “{name}”? This may affect apps or Windows features that depend on it.",PrimaryButtonText=action,CloseButtonText="Cancel",DefaultButton=ContentDialogButton.Close};if(await dialog.ShowAsync()!=ContentDialogResult.Primary)return;
        try{await Task.Run(()=>{using var s=new ServiceController(name);if(action!="Start"&&!s.CanStop)throw new InvalidOperationException("Windows does not allow this service to be stopped.");if(action=="Start")s.Start();else if(action=="Stop")s.Stop();else{s.Stop();s.WaitForStatus(ServiceControllerStatus.Stopped,TimeSpan.FromSeconds(15));s.Start();}s.WaitForStatus(action=="Stop"?ServiceControllerStatus.Stopped:ServiceControllerStatus.Running,TimeSpan.FromSeconds(15));});if(_toolStatus is not null)_toolStatus.Text=$"{action} request completed for {name}.";RefreshServices();}catch(Exception ex){if(_toolStatus is not null)_toolStatus.Text=$"Service action failed: {ex.Message}";}
    }

    private void BuildSystemInfo()
    {
        var stack=ToolLayout("Hardware and Windows details reported by this computer.");try{using var searcher=new ManagementObjectSearcher("SELECT Caption, Version, BuildNumber, OSArchitecture, TotalVisibleMemorySize FROM Win32_OperatingSystem");var os=searcher.Get().Cast<ManagementObject>().FirstOrDefault();using var cpuSearch=new ManagementObjectSearcher("SELECT Name FROM Win32_Processor");var cpus=cpuSearch.Get().Cast<ManagementObject>().Select(m=>Convert.ToString(m["Name"])??"Unknown processor").ToArray();using var boardSearch=new ManagementObjectSearcher("SELECT Manufacturer, Product FROM Win32_BaseBoard");var board=boardSearch.Get().Cast<ManagementObject>().FirstOrDefault();AddInfo(stack,"Device name",Environment.MachineName);AddInfo(stack,"Windows",Convert.ToString(os?["Caption"]));AddInfo(stack,"Version / build",$"{os?["Version"]} ({os?["BuildNumber"]})");AddInfo(stack,"Architecture",Convert.ToString(os?["OSArchitecture"]));AddInfo(stack,"Processor",string.Join("; ",cpus));AddInfo(stack,"Memory",FormatBytes((long)(Convert.ToUInt64(os?["TotalVisibleMemorySize"]??0UL)*1024)));AddInfo(stack,"Baseboard",$"{board?["Manufacturer"]} {board?["Product"]}");AddInfo(stack,".NET",RuntimeInformation.FrameworkDescription);}catch(Exception ex){stack.Children.Add(Label(ex.Message,13,false,"#E8EEF2"));}
    }
    private void BuildUpdates()
    {
        var stack=ToolLayout("Search Windows Update from within Matrix, review the available software updates, then choose which ones to install.");
        var actions=new StackPanel{Orientation=Orientation.Horizontal,Spacing=8};var search=new Button{Content="Search for updates"};search.Click+=async(_,_)=>await SearchUpdates();var install=new Button{Content="Download and install selected",IsEnabled=false};install.Click+=async(_,_)=>await InstallSelectedUpdates();actions.Children.Add(search);actions.Children.Add(install);stack.Children.Add(actions);
        _toolList=new ListView{SelectionMode=ListViewSelectionMode.Multiple,MaxHeight=560};_toolList.SelectionChanged+=(_,_)=>install.IsEnabled=_toolList.SelectedItems.Count>0;stack.Children.Add(_toolList);_toolStatus=Label("Updates are only downloaded after you select them and confirm installation.",12,false,"#A4B1BB");stack.Children.Add(_toolStatus);
    }
    private async Task SearchUpdates()
    {
        if(_toolList is null)return;_toolList.IsEnabled=false;if(_toolStatus is not null)_toolStatus.Text="Searching Windows Update. This may take several minutes…";
        try{var rows=await OnSta(SearchAvailableUpdates);_toolList.Items.Clear();foreach(var update in rows){var text=Label($"{update.Title}    {(string.IsNullOrWhiteSpace(update.Kb)?"":"KB"+update.Kb+"    ")}Downloaded: {(update.Downloaded?"Yes":"No")}",13,false,"#DCE5EA");text.Tag=update;_toolList.Items.Add(text);}if(_toolStatus is not null)_toolStatus.Text=rows.Count==0?"No applicable updates were found.":$"Found {rows.Count} updates. Select the ones to install.";}catch(Exception ex){if(_toolStatus is not null)_toolStatus.Text=$"Windows Update search failed: {ex.Message}";}finally{_toolList.IsEnabled=true;}
    }
    private async Task InstallSelectedUpdates()
    {
        if(_toolList is null)return;var selected=_toolList.SelectedItems.OfType<TextBlock>().Select(x=>x.Tag).OfType<UpdateEntry>().ToArray();if(selected.Length==0)return;
        var summary=string.Join("\n",selected.Take(5).Select(x=>"• "+x.Title));if(selected.Length>5)summary+=$"\n• and {selected.Length-5} more";
        var dialog=new ContentDialog{XamlRoot=Root.XamlRoot,Title="Install Windows updates?",Content=$"Download and install {selected.Length} selected update(s)?\n\n{summary}\n\nWindows may require a restart to finish installing.",PrimaryButtonText="Install updates",CloseButtonText="Cancel",DefaultButton=ContentDialogButton.Close};if(await dialog.ShowAsync()!=ContentDialogResult.Primary)return;
        _toolList.IsEnabled=false;if(_toolStatus is not null)_toolStatus.Text="Downloading and installing selected updates. Keep Matrix open…";try{var message=await OnSta(()=>InstallUpdates(selected.Select(x=>x.Id).ToHashSet(StringComparer.OrdinalIgnoreCase)));if(_toolStatus is not null)_toolStatus.Text=message;await SearchUpdates();}catch(Exception ex){if(_toolStatus is not null)_toolStatus.Text=$"Update installation failed: {ex.Message}";}finally{if(_toolList is not null)_toolList.IsEnabled=true;}
    }
    private static List<UpdateEntry> SearchAvailableUpdates()
    {
        dynamic? session=null,searcher=null,result=null;try{var type=Type.GetTypeFromProgID("Microsoft.Update.Session")??throw new InvalidOperationException("Windows Update Agent is unavailable.");session=Activator.CreateInstance(type)!;searcher=session.CreateUpdateSearcher();result=searcher.Search("IsInstalled=0 and IsHidden=0 and Type='Software'");dynamic updates=result.Updates;int count=Convert.ToInt32(updates.Count,CultureInfo.InvariantCulture);var list=new List<UpdateEntry>(count);for(int i=0;i<count;i++){dynamic item=updates.Item(i);string id=Convert.ToString(item.Identity.UpdateID,CultureInfo.InvariantCulture)??"";string title=Convert.ToString(item.Title,CultureInfo.InvariantCulture)??"Windows update";string kb="";try{dynamic articles=item.KBArticleIDs;if(Convert.ToInt32(articles.Count,CultureInfo.InvariantCulture)>0)kb=Convert.ToString(articles.Item(0),CultureInfo.InvariantCulture)??"";ReleaseCom(articles);}catch{}bool downloaded=Convert.ToBoolean(item.IsDownloaded,CultureInfo.InvariantCulture);list.Add(new UpdateEntry(id,title,kb,downloaded));ReleaseCom(item);}ReleaseCom(updates);return list;}finally{ReleaseCom(result);ReleaseCom(searcher);ReleaseCom(session);}
    }
    private static string InstallUpdates(HashSet<string> ids)
    {
        dynamic? session=null,searcher=null,result=null,collection=null,downloader=null,installer=null;try{var sessionType=Type.GetTypeFromProgID("Microsoft.Update.Session")??throw new InvalidOperationException("Windows Update Agent is unavailable.");var collectionType=Type.GetTypeFromProgID("Microsoft.Update.UpdateColl")??throw new InvalidOperationException("Windows Update collection API is unavailable.");session=Activator.CreateInstance(sessionType)!;searcher=session.CreateUpdateSearcher();result=searcher.Search("IsInstalled=0 and IsHidden=0 and Type='Software'");dynamic available=result.Updates;collection=Activator.CreateInstance(collectionType)!;for(int i=0;i<Convert.ToInt32(available.Count,CultureInfo.InvariantCulture);i++){dynamic item=available.Item(i);string id=Convert.ToString(item.Identity.UpdateID,CultureInfo.InvariantCulture)??"";if(ids.Contains(id)){try{item.AcceptEula();}catch{}collection.Add(item);}else ReleaseCom(item);}int count=Convert.ToInt32(collection.Count,CultureInfo.InvariantCulture);if(count==0)throw new InvalidOperationException("The selected updates are no longer available.");downloader=session.CreateUpdateDownloader();downloader.Updates=collection;dynamic downloadResult=downloader.Download();int downloadCode=Convert.ToInt32(downloadResult.ResultCode,CultureInfo.InvariantCulture);ReleaseCom(downloadResult);if(downloadCode>=4)throw new InvalidOperationException("Windows Update could not download every selected update.");installer=session.CreateUpdateInstaller();installer.Updates=collection;dynamic installResult=installer.Install();int resultCode=Convert.ToInt32(installResult.ResultCode,CultureInfo.InvariantCulture);bool reboot=Convert.ToBoolean(installResult.RebootRequired,CultureInfo.InvariantCulture);ReleaseCom(installResult);if(resultCode>=4)throw new InvalidOperationException("Windows Update reported that installation failed.");return reboot?"Installation finished. Windows requires a restart to complete the updates.":"Installation finished. No restart was requested.";}finally{ReleaseCom(installer);ReleaseCom(downloader);ReleaseCom(collection);ReleaseCom(result);ReleaseCom(searcher);ReleaseCom(session);}
    }
    private static Task<T> OnSta<T>(Func<T> action){var source=new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);var thread=new Thread(()=>{try{source.SetResult(action());}catch(Exception ex){source.SetException(ex);}}){IsBackground=true,Name="Matrix Windows API"};thread.SetApartmentState(ApartmentState.STA);thread.Start();return source.Task;}
    private static void ReleaseCom(object? value){if(value is not null&&Marshal.IsComObject(value))try{Marshal.FinalReleaseComObject(value);}catch{}}
    private sealed record UpdateEntry(string Id,string Title,string Kb,bool Downloaded);
    private void BuildSettings(){var stack=ToolLayout("Matrix uses the Windows dark theme with the green Matrix accent.");stack.Children.Add(Label("Accent color",15,true,"#E8EEF2"));var tips=new[]{("Emerald","#45D483"),("Mint","#56CDB5"),("Lime","#B5D447")};foreach(var (name,color) in tips){var b=new Button{Content=name,Tag=color,Margin=new Thickness(0,4,0,4)};b.Click+=(_,_)=>{var selected=Parse((string)b.Tag);Root.Resources["MatrixGreen"]=new SolidColorBrush(selected);};stack.Children.Add(b);}stack.Children.Add(Label("More appearance and accessibility options will be added alongside the remaining tool pages.",13,false,"#A4B1BB"));}
    private StackPanel ToolLayout(string description){_toolList=null;_toolStatus=null;var scroll=new ScrollViewer{VerticalScrollBarVisibility=ScrollBarVisibility.Auto};var stack=new StackPanel{Spacing=14,MaxWidth=1100,HorizontalAlignment=HorizontalAlignment.Left};var intro=Card();intro.Padding=new Thickness(18);intro.Child=Label(description,14,false,"#A4B1BB");stack.Children.Add(intro);scroll.Content=stack;PageHost.Children.Add(scroll);return stack;}
    private static void AddInfo(Panel panel,string label,string? value){var card=Card();card.Padding=new Thickness(14);var row=new Grid();row.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(190)});row.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});row.Children.Add(Label(label,13,false,"#A4B1BB"));var val=Label(string.IsNullOrWhiteSpace(value)?"Not available":value,14,true,"#E8EEF2");Grid.SetColumn(val,1);row.Children.Add(val);card.Child=row;panel.Children.Add(card);}
    private static string FormatBytes(long bytes)=>bytes<0?"—":bytes>=1L<<30?$"{bytes/(double)(1L<<30):0.0} GB":$"{bytes/(double)(1L<<20):0} MB";
    private static bool ReadSystemTimes(out ulong idle,out ulong kernel,out ulong user){var ok=GetSystemTimes(out var i,out var k,out var u);idle=((ulong)i.High<<32)|i.Low;kernel=((ulong)k.High<<32)|k.Low;user=((ulong)u.High<<32)|u.Low;return ok;}
    [StructLayout(LayoutKind.Sequential)]private struct FileTime{public uint Low;public uint High;}
    [StructLayout(LayoutKind.Sequential)]private struct MemoryStatus{public uint Length;public uint MemoryLoad;public ulong TotalPhys;public ulong AvailPhys;public ulong TotalPageFile;public ulong AvailPageFile;public ulong TotalVirtual;public ulong AvailVirtual;public ulong AvailExtendedVirtual;}
    [DllImport("kernel32.dll")]private static extern bool GetSystemTimes(out FileTime idle,out FileTime kernel,out FileTime user);
    [DllImport("kernel32.dll",EntryPoint="GlobalMemoryStatusEx",SetLastError=true)]private static extern bool GlobalMemoryStatusEx(out MemoryStatus buffer);

    private void BuildCalculator()
    {
        var root=new Grid(); root.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)}); root.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(420,GridUnitType.Pixel)});
        var intro=new StackPanel{VerticalAlignment=VerticalAlignment.Center,Spacing=12,MaxWidth=520,Margin=new Thickness(0,0,38,0)};
        intro.Children.Add(Label("CALCULATOR",11,true,"#70D99B")); intro.Children.Add(Label("Simple when you need it.\nReady when you don’t.",30,true,"#E8EEF2")); intro.Children.Add(Label("Use the keypad, your keyboard, or copy a result straight into your work.",14,false,"#A4B1BB")); root.Children.Add(intro);
        var panel=Card(); panel.Padding=new Thickness(20); panel.HorizontalAlignment=HorizontalAlignment.Stretch; panel.VerticalAlignment=VerticalAlignment.Center; panel.MaxWidth=420;
        var body=new StackPanel{Spacing=12}; var screen=Card(); screen.Padding=new Thickness(18,15,18,15); screen.Background=new SolidColorBrush(Color.FromArgb(255,11,17,21));
        var screenStack=new StackPanel{Spacing=4}; _expression=Label("READY",12,false,"#70D99B"); _expression.HorizontalAlignment=HorizontalAlignment.Right; _display=Label("0",42,false,"#E8F4EC"); _display.HorizontalAlignment=HorizontalAlignment.Right; screenStack.Children.Add(_expression); screenStack.Children.Add(_display); screen.Child=screenStack; body.Children.Add(screen);
        string[][] keys=[["%","CE","C","⌫"],["1/x","x²","√x","÷"],["7","8","9","×"],["4","5","6","−"],["1","2","3","+"],["±","0",".","="]];
        var grid=new Grid(); for(int c=0;c<4;c++) grid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)}); for(int r=0;r<keys.Length;r++)grid.RowDefinitions.Add(new RowDefinition{Height=new GridLength(1,GridUnitType.Star)});
        for(int r=0;r<keys.Length;r++) for(int c=0;c<4;c++){var label=keys[r][c];var b=new Button{Content=label,Style=(Style)Root.Resources["CalcKey"],Background=new SolidColorBrush(Color.FromArgb(255,25,36,45)),Foreground=new SolidColorBrush(Color.FromArgb(255,213,224,231))}; if(c==3||label is "1/x" or "x²" or "√x" or "%") b.Foreground=new SolidColorBrush(Color.FromArgb(255,112,217,155)); if(label=="="){b.Background=new SolidColorBrush(Color.FromArgb(255,69,212,131));b.Foreground=new SolidColorBrush(Colors.Black);} b.Click+=CalculatorKey_Click; Grid.SetRow(b,r);Grid.SetColumn(b,c);grid.Children.Add(b);}
        body.Children.Add(grid); panel.Child=body; Grid.SetColumn(panel,1); root.Children.Add(panel); PageHost.Children.Add(root);
        _calculatorLayout=root; _calculatorIntro=intro; _calculatorPanel=panel; ApplyCalculatorLayout(PageHost.ActualWidth);
    }

    private void CalculatorKey_Click(object sender, RoutedEventArgs e)
    {
        if(sender is not Button b)return; HandleCalculatorKey((string)b.Content);
    }
    private void Root_KeyDown(object sender,Microsoft.UI.Xaml.Input.KeyRoutedEventArgs e)
    {
        if(_page!="calculator")return;string? key=e.Key switch
        {
            Windows.System.VirtualKey.Number0 or Windows.System.VirtualKey.NumberPad0=>"0",Windows.System.VirtualKey.Number1 or Windows.System.VirtualKey.NumberPad1=>"1",Windows.System.VirtualKey.Number2 or Windows.System.VirtualKey.NumberPad2=>"2",Windows.System.VirtualKey.Number3 or Windows.System.VirtualKey.NumberPad3=>"3",Windows.System.VirtualKey.Number4 or Windows.System.VirtualKey.NumberPad4=>"4",Windows.System.VirtualKey.Number5 or Windows.System.VirtualKey.NumberPad5=>"5",Windows.System.VirtualKey.Number6 or Windows.System.VirtualKey.NumberPad6=>"6",Windows.System.VirtualKey.Number7 or Windows.System.VirtualKey.NumberPad7=>"7",Windows.System.VirtualKey.Number8 or Windows.System.VirtualKey.NumberPad8=>"8",Windows.System.VirtualKey.Number9 or Windows.System.VirtualKey.NumberPad9=>"9",
            Windows.System.VirtualKey.Add=>"+",Windows.System.VirtualKey.Subtract=>"−",Windows.System.VirtualKey.Multiply=>"×",Windows.System.VirtualKey.Divide=>"÷",Windows.System.VirtualKey.Decimal=>".",Windows.System.VirtualKey.Enter=>"=",Windows.System.VirtualKey.Back=>"⌫",Windows.System.VirtualKey.Delete=>"C",_=>null
        };if(key is null&&e.Key.ToString()=="OemPeriod")key=".";if(key is not null){HandleCalculatorKey(key);e.Handled=true;}
    }
    private void HandleCalculatorKey(string k)
    {
        if(_display is null||_expression is null)return; decimal value=ReadDisplay();
        try {
            if(k is "C" or "CE") { _display.Text="0"; if(k=="C"){_stored=0;_operation=null;_expression.Text="READY";} _newEntry=true; return; }
            if(k=="⌫"){_display.Text=_display.Text.Length<=1||_display.Text.Length==2&&_display.Text[0]=='-'?"0":_display.Text[..^1];return;}
            if(k=="±"){_display.Text=Format(-value);return;} if(k=="%") {_display.Text=Format(value/100);return;}
            if(k=="1/x"){_display.Text=Format(1/value);return;} if(k=="x²"){_display.Text=Format(value*value);return;} if(k=="√x"){_display.Text=Format((decimal)Math.Sqrt((double)value));return;}
            if(k=="."){if(_newEntry){_display.Text="0.";_newEntry=false;}else if(!_display.Text.Contains('.'))_display.Text+=".";return;}
            if(k is "+" or "−" or "×" or "÷"){_stored=value;_operation=k;_expression.Text=$"{Format(value)}  {k}";_newEntry=true;return;}
            if(k=="="){if(_operation is not null){var right=value;var result=_operation switch{"+"=>_stored+right,"−"=>_stored-right,"×"=>_stored*right,"÷"=>right==0?throw new DivideByZeroException():_stored/right,_=>right};_expression.Text=$"{Format(_stored)} {_operation} {Format(right)} =";_display.Text=Format(result);_operation=null;_newEntry=true;}return;}
            if(_newEntry||_display.Text=="0")_display.Text=k;else _display.Text+=k;_newEntry=false;
        } catch { _display.Text="Cannot divide by zero"; _newEntry=true; }
    }
    private decimal ReadDisplay()=>decimal.Parse(_display?.Text??"0",CultureInfo.InvariantCulture);
    private static string Format(decimal value)=>value.ToString("G",CultureInfo.InvariantCulture);
    private void Refresh_Click(object sender,RoutedEventArgs e){ if(_page=="overview")ShowPage("overview");else if(_page=="processes")_=RefreshProcesses();else if(_page=="events")_=RefreshEvents();else if(_page=="services")RefreshServices();else if(_page=="devices")LoadWmiList("SELECT Name, Manufacturer, Status FROM Win32_PnPEntity","Devices");else if(_page=="performance")RefreshPerformance();else if(_page=="update")_=SearchUpdates();else if(_page=="system")ShowPage("system"); }
    private void PageHost_SizeChanged(object sender,SizeChangedEventArgs e){if(_page=="calculator")ApplyCalculatorLayout(e.NewSize.Width);else if(_page=="overview")ApplyOverviewLayout(e.NewSize.Width);}
    private void ApplyOverviewLayout(double width)
    {
        if(_overviewCardsGrid is null)return;bool compact=width<860;_overviewCardsGrid.ColumnDefinitions.Clear();_overviewCardsGrid.RowDefinitions.Clear();
        if(compact){_overviewCardsGrid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});for(int i=0;i<_overviewCards.Count;i++){_overviewCardsGrid.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});Grid.SetColumn(_overviewCards[i],0);Grid.SetRow(_overviewCards[i],i);_overviewCards[i].Margin=new Thickness(0,0,0,10);}}
        else{for(int i=0;i<_overviewCards.Count;i++)_overviewCardsGrid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});foreach(var card in _overviewCards){Grid.SetRow(card,0);card.Margin=new Thickness(0,0,14,0);}}
    }
    private void ApplyCalculatorLayout(double width)
    {
        if(_calculatorLayout is null||_calculatorIntro is null||_calculatorPanel is null)return;
        bool compact=width<900;
        _calculatorLayout.ColumnDefinitions[0].Width=compact?new GridLength(0):new GridLength(1,GridUnitType.Star);
        _calculatorLayout.ColumnDefinitions[1].Width=new GridLength(compact?Math.Max(280,Math.Min(420,width-56)):420,GridUnitType.Pixel);
        _calculatorIntro.Visibility=compact?Visibility.Collapsed:Visibility.Visible;
        _calculatorPanel.HorizontalAlignment=compact?HorizontalAlignment.Center:HorizontalAlignment.Stretch;
    }
    private void QuickNavigate(object sender,RoutedEventArgs e){if(sender is Button{Tag:string tag}){foreach(var v in Navigation.MenuItems.OfType<NavigationViewItem>().Concat(Navigation.FooterMenuItems.OfType<NavigationViewItem>()))if((string?)v.Tag==tag){Navigation.SelectedItem=v;return;}}}
    private static Border Card()=>new(){Background=new SolidColorBrush(Color.FromArgb(255,20,29,37)),BorderBrush=new SolidColorBrush(Color.FromArgb(255,41,54,64)),BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(14)};
    private static TextBlock Label(string text,double size,bool bold,string color)=>new(){Text=text,FontSize=size,FontWeight=bold?Microsoft.UI.Text.FontWeights.SemiBold:Microsoft.UI.Text.FontWeights.Normal,Foreground=new SolidColorBrush(Parse(color)),TextWrapping=TextWrapping.Wrap};
    private static Color Parse(string hex)=>Color.FromArgb(255,Convert.ToByte(hex[1..3],16),Convert.ToByte(hex[3..5],16),Convert.ToByte(hex[5..7],16));
}

