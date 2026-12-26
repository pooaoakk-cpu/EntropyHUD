using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using System.Reflection;
[assembly: AssemblyTitle("Entropy HUD")]
[assembly: AssemblyProduct("Entropy HUD")]
[assembly: AssemblyDescription("Independent EVE Online combat log overlay")]
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: AssemblyFileVersion("1.0.0.0")]

sealed class Hit {
 public DateTime T; public bool Out, Miss; public int Amount; public string Target, Source; public bool Critical;
}
sealed class CapDrain { public DateTime T; public double Amount; } sealed class LogReader {
 public string Root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),"EVE","logs","Gamelogs");
 static readonly Regex Re = new Regex(@"\[\s*(\d{4}\.\d\d\.\d\d \d\d:\d\d:\d\d)\s*\]\s*\(combat\).*?<color=0x(ff00ffff|ffcc0000)><b>(\d+)</b>",RegexOptions.IgnoreCase|RegexOptions.Compiled);
 static readonly Regex Names = new Regex("localized hint=\"([^\"]+)\"",RegexOptions.Compiled);
 public List<Hit> Hits=new List<Hit>(); public List<CapDrain> Neuts=new List<CapDrain>(); public string Status="WAITING FOR LOG"; public string FileName="";
 string path=""; long len=-1; DateTime written=DateTime.MinValue;
 static readonly Regex NeutRe=new Regex(@"\[\s*(\d{4}\.\d\d\.\d\d \d\d:\d\d:\d\d)\s*\]\s*\(combat\).*?<color=0xffe57f7f><b>([\d.,]+)\s*(?:GJ|\u0413\u0414\u0436)</b>.*?(?:neutraliz|\u043d\u0435\u0439\u0442\u0440\u0430\u043b\u0438\u0437)",RegexOptions.IgnoreCase|RegexOptions.Compiled);
 public static CapDrain ParseNeut(string line){var m=NeutRe.Match(line);if(!m.Success)return null;DateTime t;double val;if(!DateTime.TryParseExact(m.Groups[1].Value,"yyyy.MM.dd HH:mm:ss",CultureInfo.InvariantCulture,DateTimeStyles.AssumeUniversal|DateTimeStyles.AdjustToUniversal,out t)||!double.TryParse(m.Groups[2].Value.Replace(',','.'),NumberStyles.Float,CultureInfo.InvariantCulture,out val))return null;return new CapDrain{T=t,Amount=val};}
public static Hit Parse(string line) {
  Match m=Re.Match(line); if(!m.Success) {
   var mt=Regex.Match(line,@"\[\s*(\d{4}\.\d\d\.\d\d \d\d:\d\d:\d\d)\s*\]\s*\(combat\)\s*(.*)"); if(!mt.Success)return null;
   string body=mt.Groups[2].Value; bool ru=body.IndexOf("промах",StringComparison.OrdinalIgnoreCase)>=0; bool en=Regex.IsMatch(body,@"\bmiss(?:es|ed)?\b",RegexOptions.IgnoreCase); if(!ru&&!en)return null;
   DateTime tm;if(!DateTime.TryParseExact(mt.Groups[1].Value,"yyyy.MM.dd HH:mm:ss",CultureInfo.InvariantCulture,DateTimeStyles.AssumeUniversal|DateTimeStyles.AdjustToUniversal,out tm))return null;
   var ns=Names.Matches(body); bool outbound=body.StartsWith("Ваш",StringComparison.OrdinalIgnoreCase)||body.StartsWith("Your ",StringComparison.OrdinalIgnoreCase);
   if(outbound&&ns.Count>=2)return new Hit{T=tm,Out=true,Miss=true,Amount=0,Target=ns[1].Groups[1].Value,Source=ns[0].Groups[1].Value};
   if(!outbound&&body.Contains(":"))return new Hit{T=tm,Out=false,Miss=true,Amount=0,Target=body.Substring(0,body.IndexOf(':')).Trim().TrimEnd('*'),Source=""};
   return null;
  }
  if(line.IndexOf("нейтрализ",StringComparison.OrdinalIgnoreCase)>=0||line.IndexOf("neutraliz",StringComparison.OrdinalIgnoreCase)>=0||line.IndexOf("ГДж",StringComparison.OrdinalIgnoreCase)>=0||line.IndexOf("GJ",StringComparison.OrdinalIgnoreCase)>=0||line.IndexOf("repair",StringComparison.OrdinalIgnoreCase)>=0||line.IndexOf("восстанов",StringComparison.OrdinalIgnoreCase)>=0) return null;
  DateTime t; int amount; if(!DateTime.TryParseExact(m.Groups[1].Value,"yyyy.MM.dd HH:mm:ss",CultureInfo.InvariantCulture,DateTimeStyles.AssumeUniversal|DateTimeStyles.AdjustToUniversal,out t)||!int.TryParse(m.Groups[3].Value,out amount)) return null;
  MatchCollection n=Names.Matches(line); if(n.Count<1) return null;
  return new Hit {T=t,Out=m.Groups[2].Value.Equals("ff00ffff",StringComparison.OrdinalIgnoreCase),Amount=amount,Target=n[0].Groups[1].Value,Source=n.Count>1?n[1].Groups[1].Value:"",Critical=Regex.IsMatch(line,@"(?:\u0421\u043e\u043a\u0440\u0443\u0448\u0438\u043b|wrecks|wrecking|wrecked)\s*(?:<[^>]+>\s*)*$",RegexOptions.IgnoreCase)};
 }
 public void Refresh() {
  try {
   if(!Directory.Exists(Root)){Status="LOG FOLDER NOT FOUND";return;}
   FileInfo f=new DirectoryInfo(Root).EnumerateFiles("*.txt").OrderByDescending(x=>x.LastWriteTimeUtc).FirstOrDefault();
   if(f==null){Status="NO GAME LOG";return;}
   Status="LOG CONNECTED"; FileName=f.Name;
   if(path==f.FullName&&len==f.Length&&written==f.LastWriteTimeUtc)return;
   var next=new List<Hit>();var nextNeuts=new List<CapDrain>();
   using(var fs=new FileStream(f.FullName,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete)) {
    long start=Math.Max(0,fs.Length-2097152); fs.Seek(start,SeekOrigin.Begin);
    using(var sr=new StreamReader(fs,Encoding.UTF8,true)){if(start>0)sr.ReadLine(); string line; while((line=sr.ReadLine())!=null){Hit h=Parse(line); if(h!=null) next.Add(h);else {CapDrain n=ParseNeut(line);if(n!=null)nextNeuts.Add(n);}}}
   }
   next.Sort((a,b)=>a.T.CompareTo(b.T)); Hits=next;Neuts=nextNeuts; path=f.FullName; len=f.Length; written=f.LastWriteTimeUtc;
  } catch(IOException){Status="LOG BUSY - RETRYING";} catch(Exception e){Status=e.GetType().Name;}
 }
}
sealed class FightArchive {
 sealed class Entry {public DateTime Start,End;public string Report;}
 readonly string dir=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"EntropyHUD");
 readonly List<Entry> records=new List<Entry>();string signature="";bool closedLast=false;
 public int Count{get{return records.Count;}}
 public FightArchive(){try{string p=Path.Combine(dir,"last-three.dat");if(File.Exists(p))foreach(string line in File.ReadAllLines(p,Encoding.UTF8)){var a=line.Split('|');long st,en;if(a.Length==3&&long.TryParse(a[0],out st)&&long.TryParse(a[1],out en))records.Add(new Entry{Start=new DateTime(st,DateTimeKind.Utc),End=new DateTime(en,DateTimeKind.Utc),Report=Encoding.UTF8.GetString(Convert.FromBase64String(a[2]))});}}catch{}}
 public void Update(List<Hit> hits,List<CapDrain> neuts,DateTime now,string name){
 if(hits.Count==0)return;DateTime last=hits[hits.Count-1].T;bool closed=(now-last).TotalSeconds>=90;
 string sig=name+"|"+hits.Count+"|"+last.Ticks;if(signature==sig&&closed==closedLast)return;signature=sig;closedLast=closed;
 var groups=new List<List<Hit>>();var current=new List<Hit>();
 foreach(var h in hits){if(current.Count>0&&(h.T-current[current.Count-1].T).TotalSeconds>90){groups.Add(current);current=new List<Hit>();}current.Add(h);}if(closed&&current.Count>0)groups.Add(current);
 bool changed=false;foreach(var g in groups.Skip(Math.Max(0,groups.Count-3))){
  DateTime st=g.First().T,en=g.Last().T;if(records.Any(r=>r.Start==st&&r.End==en))continue;
  if(records.Count>=3&&en<records.Min(r=>r.End))continue;
  var old=records.Find(r=>r.Start==st);if(old!=null)records.Remove(old);records.Add(new Entry{Start=st,End=en,Report=Build(g,neuts)});changed=true;
 }
 if(changed){records.Sort((a,b)=>a.End.CompareTo(b.End));while(records.Count>3)records.RemoveAt(0);try{Directory.CreateDirectory(dir);string p=Path.Combine(dir,"last-three.dat"),tmp=p+".tmp";File.WriteAllLines(tmp,records.Select(r=>r.Start.Ticks+"|"+r.End.Ticks+"|"+Convert.ToBase64String(Encoding.UTF8.GetBytes(r.Report))),Encoding.UTF8);if(File.Exists(p))File.Replace(tmp,p,null);else File.Move(tmp,p);}catch{}}
 }
 static string Build(List<Hit> g,List<CapDrain> neuts){
 var st=g.First().T;var en=g.Last().T;var dur=en-st;long dealt=g.Where(v=>v.Out).Sum(v=>(long)v.Amount),taken=g.Where(v=>!v.Out).Sum(v=>(long)v.Amount),drones=g.Where(v=>v.Out&&Hud.IsDrone(v)).Sum(v=>(long)v.Amount);var n=neuts.Where(v=>v.T>=st&&v.T<=en).ToList();
 var s=new StringBuilder();s.AppendLine("\u0411\u041e\u0419 "+st.ToString("yyyy-MM-dd HH:mm:ss")+" UTC \u2014 "+en.ToString("HH:mm:ss")+" UTC");
 s.AppendLine("\u0414\u043b\u0438\u0442\u0435\u043b\u044c\u043d\u043e\u0441\u0442\u044c: "+dur.ToString(@"hh\:mm\:ss"));s.AppendLine("\u041d\u0430\u043d\u0435\u0441\u0435\u043d\u043e: "+dealt+" | \u041e\u0440\u0443\u0436\u0438\u0435: "+(dealt-drones)+" | \u0414\u0440\u043e\u043d\u044b: "+drones+" | \u041f\u043e\u043b\u0443\u0447\u0435\u043d\u043e: "+taken);
 s.AppendLine("\u0421\u0440\u0435\u0434\u043d\u0438\u0439 \u043d\u0430\u043d\u0435\u0441\u0451\u043d\u043d\u044b\u0439/\u043f\u043e\u043b\u0443\u0447\u0435\u043d\u043d\u044b\u0439 DPS: "+(dealt/Math.Max(1,dur.TotalSeconds)).ToString("0.0",CultureInfo.InvariantCulture)+" / "+(taken/Math.Max(1,dur.TotalSeconds)).ToString("0.0",CultureInfo.InvariantCulture));
 s.AppendLine("\u041f\u0440\u043e\u043c\u0430\u0445\u0438 \u0438\u0441\u0445\u043e\u0434\u044f\u0449\u0438\u0435/\u0432\u0445\u043e\u0434\u044f\u0449\u0438\u0435: "+g.Count(h=>h.Out&&h.Miss)+" / "+g.Count(h=>!h.Out&&h.Miss));s.AppendLine("\u041a\u0440\u0438\u0442\u044b \u0438\u0441\u0445\u043e\u0434\u044f\u0449\u0438\u0435/\u0432\u0445\u043e\u0434\u044f\u0449\u0438\u0435: "+g.Count(h=>h.Out&&h.Critical)+" / "+g.Count(h=>!h.Out&&h.Critical));
 s.AppendLine("\u041d\u0435\u0439\u0442\u0440\u0430\u043b\u0438\u0437\u0430\u0446\u0438\u044f \u043a\u0430\u043f\u0430\u0441\u0438\u0442\u043e\u0440\u0430: "+n.Sum(h=>h.Amount).ToString("0.#",CultureInfo.InvariantCulture)+" GJ ("+n.Count+" \u0441\u043e\u0431\u044b\u0442\u0438\u0439)");
 foreach(bool outbound in new[]{true,false}){var peak=g.Where(h=>h.Out==outbound&&!h.Miss).OrderByDescending(h=>h.Amount).FirstOrDefault();if(peak!=null)s.AppendLine((outbound?"\u041c\u0430\u043a\u0441\u0438\u043c\u0430\u043b\u044c\u043d\u044b\u0439 \u0438\u0441\u0445\u043e\u0434\u044f\u0449\u0438\u0439":"\u041c\u0430\u043a\u0441\u0438\u043c\u0430\u043b\u044c\u043d\u044b\u0439 \u0432\u0445\u043e\u0434\u044f\u0449\u0438\u0439")+": "+peak.Amount+" | "+peak.Target+" | "+peak.Source+(peak.Critical?" | \u041a\u0420\u0418\u0422":""));}
 s.AppendLine("\u0423\u0440\u043e\u043d \u043f\u043e \u0438\u0441\u0442\u043e\u0447\u043d\u0438\u043a\u0430\u043c:");foreach(var x in g.Where(h=>h.Out&&!h.Miss).GroupBy(h=>h.Source??"?").OrderByDescending(x=>x.Sum(v=>v.Amount)))s.AppendLine("  "+x.Key+" \u2014 "+x.Sum(v=>v.Amount));
 s.AppendLine("\u0423\u0440\u043e\u043d \u043f\u043e \u043f\u0440\u043e\u0442\u0438\u0432\u043d\u0438\u043a\u0430\u043c:");foreach(var x in g.Where(h=>h.Out&&!h.Miss).GroupBy(h=>h.Target??"?").OrderByDescending(x=>x.Sum(v=>v.Amount)))s.AppendLine("  "+x.Key+" \u2014 "+x.Sum(v=>v.Amount));
 s.AppendLine("\u0421\u043e\u0431\u044b\u0442\u0438\u044f (UTC):");var rows=new List<Tuple<DateTime,string>>();foreach(var v in g)rows.Add(Tuple.Create(v.T,(v.Out?"\u0418\u0421\u0425":"\u0412\u0425")+" | "+v.Target+" | "+(String.IsNullOrEmpty(v.Source)?"\u041e\u0440\u0443\u0434\u0438\u0435 \u043d\u0435 \u0443\u043a\u0430\u0437\u0430\u043d\u043e":v.Source)+" | "+(v.Miss?"\u041f\u0420\u041e\u041c\u0410\u0425":v.Amount.ToString())+(v.Critical?" | \u041a\u0420\u0418\u0422":"")));foreach(var v in n)rows.Add(Tuple.Create(v.T,"\u041d\u0415\u0419\u0422\u0420\u0418\u041a | -"+v.Amount.ToString("0.#",CultureInfo.InvariantCulture)+" GJ"));foreach(var v in rows.OrderBy(x=>x.Item1))s.AppendLine(v.Item1.ToString("HH:mm:ss")+" | "+v.Item2);
 return s.ToString();
 }
 public string[] Titles(){string[] names={"\u041f\u043e\u0441\u043b\u0435\u0434\u043d\u0438\u0439 \u0431\u043e\u0439","\u041f\u0440\u0435\u0434\u044b\u0434\u0443\u0449\u0438\u0439 \u0431\u043e\u0439","\u0415\u0449\u0451 \u0440\u0430\u043d\u044c\u0448\u0435"};return records.OrderByDescending(x=>x.End).Select((r,i)=>names[i]+"  \u2022  "+r.Start.ToString("HH:mm")+" UTC  \u00b7  "+(r.End-r.Start).ToString(@"mm\:ss")).ToArray();}
 public string ExportText(int index=-1){var chosen=records.OrderByDescending(x=>x.End).ToList();if(index>=0)chosen=chosen.Skip(index).Take(1).ToList();if(chosen.Count==0)return null;var s=new StringBuilder("ENTROPY HUD \u2014 \u0430\u0440\u0445\u0438\u0432 \u0431\u043e\u0451\u0432\r\n\u0413\u0440\u0430\u043d\u0438\u0446\u0430 \u0431\u043e\u044f: 90 \u0441\u0435\u043a\u0443\u043d\u0434 \u0431\u0435\u0437 \u0431\u043e\u0435\u0432\u044b\u0445 \u0441\u043e\u0431\u044b\u0442\u0438\u0439.\r\n\r\n");int i=1;foreach(var r in chosen)s.AppendLine("===== "+(i++)+" =====").AppendLine(r.Report);return s.ToString();}
 public string Export(int index=-1){string txt=ExportText(index);if(txt==null)return null;string folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),"Entropy HUD","Reports");Directory.CreateDirectory(folder);string path=Path.Combine(folder,"EntropyHUD_"+DateTime.Now.ToString("yyyyMMdd_HHmmss_fff")+(index>=0?"_fight"+(index+1):"_all")+".txt");File.WriteAllText(path,txt,new UTF8Encoding(true));return path;}

}
sealed class Hud : Form {
 LogReader reader=new LogReader(); FightArchive archive=new FightArchive();ContextMenuStrip historyMenu;DateTime exportTime=DateTime.MinValue;string exportLabel="";float archiveGlow=0;Rectangle HistoryRect(){if(ClientSize.Width>=500||three)return new Rectangle(ModeRect().Right+6,5,ClientSize.Width>=500?72:62,23);return small?Rectangle.Empty:new Rectangle(9,ClientSize.Height-19,64,16);} Timer data=new Timer(), animation=new Timer();
 readonly Color bg=Color.FromArgb(12,7,20), card=Color.FromArgb(32,22,47), green=Color.FromArgb(111,239,166), red=Color.FromArgb(255,117,129), muted=Color.FromArgb(177,152,196), white=Color.FromArgb(244,234,255);
 DateTime reset=DateTime.MinValue,start=DateTime.MinValue,last=DateTime.MinValue; bool dragging=false,small=false; Point offset; List<Hit> feed=new List<Hit>(); int missesOut,missesIn; int scroll=0,previousTotal=0;float resetGlow=0,minGlow=0,closeGlow=0,modeGlow=0;Rectangle MinRect(){return new Rectangle(ClientSize.Width-59,5,25,23);}Rectangle CloseRect(){return new Rectangle(ClientSize.Width-30,5,25,23);}DateTime resetClick=DateTime.MinValue;Rectangle ResetRect(){return new Rectangle(ClientSize.Width-66,34,56,22);} bool scrolling=false; readonly Color accent=Color.FromArgb(181,104,245); static readonly Image atlas=LoadAtlas(); static readonly Image tentacles=LoadArt("Tentacles.png");static readonly Image impacts=LoadArt("ImpactArt.png");static readonly Image damageArt=LoadArt("DamageArt.png");static readonly Dictionary<string,int> weaponIds=new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase){{"Veles Heavy Entropic Disintegrator",47919},{"Heavy Entropic Disintegrator II",47918},{"Heavy Entropic Disintegrator I",47273},{"Guristas Inferno Heavy Missile",27445},{"Inferno Heavy Missile",208},{"Phantasmata Missile",30426},{"Praedormitan Missile",30428},{"Caldari Navy Vespa",31874},{"Federation Navy Ogre",31884},{"Hobgoblin II",2456},{"Hornet II",2466},{"Hammerhead I",2183},{"Hammerhead II",2185},{"Mega Pulse Laser II",3057},{"Rapid Heavy Missile Launcher II",33450},{"Rapid Heavy Missile Launcher I",33448},{"Inferno Auto-Targeting Heavy Missile I",1824},{"Mystic M",47931},{"Occult M",47930},{"Scorch L",12820},{"Conflagration L",12816}};static readonly Dictionary<int,Image> weaponImages=new Dictionary<int,Image>();static readonly Dictionary<string,int> npcIds=new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase){{"Sleepless Defender",30192},{"Sleepless Upholder",30193},{"Sleepless Preserver",30194},{"Sleepless Safeguard",30195},{"Sleepless Guardian",30199},{"Awakened Defender",30203},{"Awakened Upholder",30204},{"Awakened Preserver",30205},{"Awakened Keeper",30207},{"Emergent Defender",30212},{"Emergent Upholder",30213},{"Emergent Preserver",30214},{"Emergent Keeper",30216},{"Caldari Navy Vespa",31874},{"Federation Navy Ogre",31884}};static readonly Dictionary<int,Image> portraits=new Dictionary<int,Image>();
 const int W=660,H=334; bool three=true;int compactWidth=336,wideWidth=660,scrollLane=0; readonly List<Hit>[] lanes={new List<Hit>(),new List<Hit>(),new List<Hit>()}; readonly int[] laneScroll=new int[3],laneTotals=new int[3]; Rectangle ModeRect(){return new Rectangle(9,5,ClientSize.Width>=500?104:ClientSize.Width>=315?94:62,23);}float ColumnScale(){return Math.Min(1f,ClientSize.Width/610f);}int Rows3(){int logicalHeight=(int)(59+(ClientSize.Height-59)/Math.Max(.1f,ColumnScale()));return Math.Max(1,Math.Min(20,(logicalHeight-94)/44));}int LaneOf(Hit h){return !h.Out?2:Kind(h.Source)=="drone"?0:1;}int LaneStart(int l){int left=ClientSize.Width/4;return l==0?0:l==1?left:left+(ClientSize.Width-left)/2;}int LaneEnd(int l){return l==2?ClientSize.Width:LaneStart(l+1);}int LaneAt(int x){return x<LaneEnd(0)?0:x<LaneEnd(1)?1:2;}void ToggleMode(){if(historyMenu!=null&&historyMenu.Visible)historyMenu.Close();if(three){wideWidth=ClientSize.Width;three=false;ClientSize=new Size(compactWidth,ClientSize.Height);}else{compactWidth=ClientSize.Width;three=true;ClientSize=new Size(Math.Max(480,wideWidth),Math.Max(130,ClientSize.Height));}Rectangle area=Screen.FromPoint(Location).WorkingArea;Location=new Point(Math.Max(area.Left,Math.Min(Location.X,area.Right-Width)),Math.Max(area.Top,Math.Min(Location.Y,area.Bottom-Height)));Invalidate();} const int Edge=6; int savedHeight=H, resizeEdge=0; Point resizeOrigin; Rectangle resizeBounds;
 int Rows(){return Math.Max(1,Math.Min(20,(ClientSize.Height-73)/44));}
 int Edges(Point p){int mask=0;if(p.X<Edge)mask|=1;else if(p.X>=ClientSize.Width-Edge)mask|=2;if(p.Y<Edge)mask|=4;else if(p.Y>=ClientSize.Height-Edge)mask|=8;return mask;}
 Cursor ResizeCursor(int mask){if(mask==5||mask==10)return Cursors.SizeNWSE;if(mask==6||mask==9)return Cursors.SizeNESW;if((mask&3)!=0)return Cursors.SizeWE;if((mask&12)!=0)return Cursors.SizeNS;return Cursors.Default;}
 void ResizeWindow(Point p){int dx=p.X-resizeOrigin.X,dy=p.Y-resizeOrigin.Y;int x=resizeBounds.X,y=resizeBounds.Y,w=resizeBounds.Width,h=resizeBounds.Height;int minH=small?57:(three?Math.Max(120,(int)(59+87*ColumnScale())):120);if((resizeEdge&1)!=0){w=Math.Max(three?480:260,resizeBounds.Width-dx);x=resizeBounds.Right-w;}if((resizeEdge&2)!=0)w=Math.Max(three?480:260,resizeBounds.Width+dx);if(!small){if((resizeEdge&4)!=0){h=Math.Max(minH,resizeBounds.Height-dy);y=resizeBounds.Bottom-h;}if((resizeEdge&8)!=0)h=Math.Max(minH,resizeBounds.Height+dy);}Bounds=new Rectangle(x,y,w,h);Invalidate();}

 public Hud(){
 Text="Entropy HUD"; try{Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);}catch{} FormBorderStyle=FormBorderStyle.None; DoubleBuffered=true; TopMost=true; ShowInTaskbar=true; ClientSize=new Size(W,H); BackColor=bg; Opacity=.96; MinimumSize=new Size(260,57); ResizeRedraw=true; StartPosition=FormStartPosition.Manual;
 Rectangle screenRect=Screen.PrimaryScreen.WorkingArea; Location=new Point(screenRect.Left+(screenRect.Width-W)/2,screenRect.Top+18);
 data.Interval=750;data.Tick+=(s,e)=>UpdateData();animation.Interval=75;animation.Tick+=(s,e)=>{float target=ResetRect().Contains(PointToClient(System.Windows.Forms.Cursor.Position))?1f:0f;resetGlow+=(target-resetGlow)*.38f;var q=PointToClient(System.Windows.Forms.Cursor.Position);minGlow+=((MinRect().Contains(q)?1f:0f)-minGlow)*.38f;closeGlow+=((CloseRect().Contains(q)?1f:0f)-closeGlow)*.38f;modeGlow+=((ModeRect().Contains(q)?1f:0f)-modeGlow)*.38f;archiveGlow+=((HistoryRect().Contains(q)?1f:0f)-archiveGlow)*.38f;Invalidate();};data.Start();animation.Start();UpdateData();
 MouseDown+=(s,e)=>{if(e.Button!=MouseButtons.Left)return;if(HistoryRect().Contains(e.Location)){ShowHistoryMenu();return;}if(ModeRect().Contains(e.Location)){ToggleMode();return;}if(!small&&FollowRect().Contains(e.Location)){scroll=0;Array.Clear(laneScroll,0,3);Invalidate();return;}int lane=LaneAt(e.X);int laneRight=LaneEnd(lane);if(!small&&three&&e.X>=laneRight-14&&e.X<laneRight-4&&e.Y>=81&&e.Y<ClientSize.Height-18){scrollLane=lane;scrolling=true;Capture=true;ScrollAt(e.Y);return;}if(!small&&!three&&e.X>=ClientSize.Width-14&&e.X<ClientSize.Width-5&&e.Y>=59&&e.Y<ClientSize.Height-18){scrolling=true;Capture=true;ScrollAt(e.Y);return;}int edge=Edges(e.Location);if(edge!=0&&(!small||(edge&3)!=0)){resizeEdge=edge;resizeOrigin=Cursor.Position;resizeBounds=Bounds;Capture=true;return;}int w=ClientSize.Width;if(CloseRect().Contains(e.Location)){Close();return;}if(MinRect().Contains(e.Location)){if(!small)savedHeight=ClientSize.Height;small=!small;ClientSize=new Size(w,small?57:savedHeight);Invalidate();return;}if(ResetRect().Contains(e.Location)){resetClick=DateTime.UtcNow;reset=resetClick;scroll=0;Array.Clear(laneScroll,0,3);UpdateData();Invalidate();return;}if(e.Y<34){dragging=true;offset=e.Location;Capture=true;}};
 MouseMove+=(s,e)=>{if(scrolling){ScrollAt(e.Y);return;}if(resizeEdge!=0){ResizeWindow(Cursor.Position);return;}if(dragging){var p=Cursor.Position;Location=new Point(p.X-offset.X,p.Y-offset.Y);return;}Cursor=(ResetRect().Contains(e.Location)||MinRect().Contains(e.Location)||CloseRect().Contains(e.Location)||ModeRect().Contains(e.Location)||HistoryRect().Contains(e.Location)||(!small&&FollowRect().Contains(e.Location)))?Cursors.Hand:ResizeCursor(Edges(e.Location));};MouseUp+=(s,e)=>{dragging=false;scrolling=false;resizeEdge=0;Capture=false;};FormClosed+=(s,e)=>{data.Stop();animation.Stop();SaveLayout();};
 }
  static string LayoutFile(){return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"EntropyHUD","layout.txt");}
 public void SaveLayout(){try{string p=LayoutFile();Directory.CreateDirectory(Path.GetDirectoryName(p));File.WriteAllText(p,string.Join(",",new[]{Left,Top,Width,small?savedHeight:Height,three?1:0,compactWidth,wideWidth}));}catch{}}
 public void LoadLayout(){try{string p=LayoutFile();if(!File.Exists(p))return;int[] a=File.ReadAllText(p).Split(',').Select(int.Parse).ToArray();if(a.Length!=7)return;three=a[4]==1;compactWidth=Math.Max(260,a[5]);wideWidth=Math.Max(480,a[6]);var area=Screen.FromPoint(new Point(a[0],a[1])).WorkingArea;int w=Math.Min(area.Width,Math.Max(three?480:260,a[2])),h=Math.Min(area.Height,Math.Max(120,a[3]));Bounds=new Rectangle(Math.Max(area.Left,Math.Min(a[0],area.Right-w)),Math.Max(area.Top,Math.Min(a[1],area.Bottom-h)),w,h);}catch{}}
protected override bool ShowWithoutActivation {get{return true;}}
 protected override CreateParams CreateParams {get{var c=base.CreateParams;c.ExStyle|=0x08000000;return c;}}
  void ScrollAt(int y){if(three){int l=scrollLane;int total3=Math.Max(0,lanes[l].Count-Rows3());int tr=Math.Max(1,ClientSize.Height-100),th=Math.Min(tr,Math.Max(14,tr*Rows3()/Math.Max(1,lanes[l].Count)));double q=(y-81-th/2.0)/Math.Max(1,tr-th);laneScroll[l]=(int)Math.Round(total3*(1-Math.Max(0,Math.Min(1,q))));Invalidate();return;}int total=Math.Max(0,feed.Count-Rows());int track=Math.Max(1,ClientSize.Height-78);int thumb=Math.Min(track,Math.Max(14,track*Rows()/Math.Max(1,feed.Count)));double f=(y-59-thumb/2.0)/Math.Max(1,track-thumb);scroll=(int)Math.Round(total*(1-Math.Max(0,Math.Min(1,f))));Invalidate();}
 protected override void OnMouseWheel(MouseEventArgs e){base.OnMouseWheel(e);if(!small){if(three){int l=LaneAt(PointToClient(System.Windows.Forms.Cursor.Position).X);laneScroll[l]=Math.Max(0,Math.Min(Math.Max(0,lanes[l].Count-Rows3()),laneScroll[l]+Math.Sign(e.Delta)*3));}else scroll=Math.Max(0,Math.Min(Math.Max(0,feed.Count-Rows()),scroll+Math.Sign(e.Delta)*3));Invalidate();}} void UpdateData(){int prevCount=previousTotal;
 reader.Refresh();DateTime now=DateTime.UtcNow;archive.Update(reader.Hits,reader.Neuts,now,reader.FileName);var h=reader.Hits.Where(x=>x.T>=reset&&x.T<=now.AddSeconds(3)).ToList();
 start=DateTime.MinValue;last=DateTime.MinValue;feed.Clear();missesOut=missesIn=0;for(int l=0;l<3;l++){var all=h.Where(k=>LaneOf(k)==l).ToList();lanes[l]=all.Skip(Math.Max(0,all.Count-20)).Reverse().ToList();if(laneScroll[l]>0)laneScroll[l]=Math.Max(0,Math.Min(Math.Max(0,lanes[l].Count-Rows3()),laneScroll[l]+Math.Max(0,all.Count-laneTotals[l])));laneTotals[l]=all.Count;}if(h.Count==0)return;
 int i=h.Count-1;last=h[i].T;while(i>0&&(h[i].T-h[i-1].T).TotalSeconds<=90)i--;start=h[i].T;
 var combat=h.Skip(i).ToList();previousTotal=h.Count;feed=h.Skip(Math.Max(0,h.Count-20)).Reverse().ToList();if(scroll>0)scroll=Math.Max(0,Math.Min(Math.Max(0,feed.Count-Rows()),scroll+Math.Max(0,previousTotal-prevCount)));missesOut=combat.Count(x=>x.Out&&x.Miss);missesIn=combat.Count(x=>!x.Out&&x.Miss);
 }
 void TextAt(Graphics g,string s,RectangleF r,float sz,Color c,bool bold=false,bool right=false,bool center=false){using(var f=new Font("Segoe UI",sz,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Point))using(var b=new SolidBrush(c))using(var sf=new StringFormat(StringFormat.GenericDefault)){sf.FormatFlags=StringFormatFlags.NoWrap;sf.Trimming=StringTrimming.EllipsisCharacter;sf.LineAlignment=StringAlignment.Center;if(center)sf.Alignment=StringAlignment.Center;else if(right)sf.Alignment=StringAlignment.Far; g.DrawString(s,f,b,r,sf);}}
 void Fill(Graphics g,RectangleF r,Color c){using(var b=new SolidBrush(c))g.FillRectangle(b,r);}
 void Outline(Graphics g,RectangleF r,float rad,Color c){using(var p=new GraphicsPath()){float d=rad*2;p.AddArc(r.X,r.Y,d,d,180,90);p.AddArc(r.Right-d,r.Y,d,d,270,90);p.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);p.AddArc(r.X,r.Bottom-d,d,d,90,90);p.CloseFigure();using(var pen=new Pen(c,1.1f))g.DrawPath(pen,p);}} void Round(Graphics g,RectangleF r,float rad,Color c){using(var p=new GraphicsPath()){float d=rad*2;p.AddArc(r.X,r.Y,d,d,180,90);p.AddArc(r.Right-d,r.Y,d,d,270,90);p.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);p.AddArc(r.X,r.Bottom-d,d,d,90,90);p.CloseFigure();using(var b=new SolidBrush(c))g.FillPath(b,p);}}
 public static bool IsDrone(Hit h){return Kind(h.Source)=="drone";} static string Kind(string weapon){string s=(weapon??"").ToLowerInvariant();if(s.Contains("missile")||s.Contains("rocket")||s.Contains("torpedo"))return "rocket";if(s.Contains("ogre")||s.Contains("vespa")||s.Contains("wasp")||s.Contains("hobgoblin")||s.Contains("hammerhead")||s.Contains("warrior")||s.Contains("warden")||s.Contains("garde")||s.Contains("bouncer")||s.Contains("curator")||s.Contains("drone")||s.Contains("hornet")||s.Contains("berserker")||s.Contains("valkyrie")||s.Contains("praetor")||s.Contains("acolyte")||s.Contains("infiltrator"))return "drone";if(s.Contains("disintegrator")||s.Contains("occult")||s.Contains("mystic")||s.Contains("tetryon")||s.Contains("baryon"))return "entropy";if(s.Contains("laser")||s.Contains("pulse")||s.Contains("beam")||s.Contains("scorch")||s.Contains("conflagration")||s.Contains("multifrequency")||s.Contains("crystal")||s.Contains("radio"))return "laser";if(s.Contains("smartbomb"))return "blast";if(s.Contains("railgun")||s.Contains("blaster")||s.Contains("autocannon")||s.Contains("artillery")||s.Contains("hybrid")||s.Contains("projectile"))return "gun";return "unknown";}
 static Image LoadAtlas(){return LoadArt("CombatIcons.png");} static Image LoadArt(string name){try{using(var st=typeof(Hud).Assembly.GetManifestResourceStream(name))using(var im=Image.FromStream(st))return new Bitmap(im);}catch{return null;}}
void DrawWeaponIcon(Graphics g,float x,float y,string k,Color c,float scale=1f){
 if(atlas==null){DrawWeaponIconVector(g,x,y,k,c,scale);return;}
 int index=k=="ship"?0:k=="sleeper"?1:k=="drone"?2:k=="rocket"?3:k=="laser"?4:k=="entropy"?5:k=="gun"?6:k=="blast"?7:k=="target"?8:k=="heat"?9:k=="critical"?10:11;
 var src=new RectangleF((index%4)*atlas.Width/4f,(index/4)*atlas.Height/3f,atlas.Width/4f,atlas.Height/3f);
 var dst=new RectangleF(x-2*scale,y-2*scale,24*scale,24*scale);
 var old=g.InterpolationMode;g.InterpolationMode=InterpolationMode.HighQualityBicubic;
 using(var attr=new System.Drawing.Imaging.ImageAttributes()){float r=.87f+.13f*c.R/255f,gr=.87f+.13f*c.G/255f,b=.87f+.13f*c.B/255f;attr.SetColorMatrix(new System.Drawing.Imaging.ColorMatrix(new float[][]{new float[]{r,0,0,0,0},new float[]{0,gr,0,0,0},new float[]{0,0,b,0,0},new float[]{0,0,0,1,0},new float[]{.065f,.065f,.065f,0,1}}));g.DrawImage(atlas,Rectangle.Round(dst),src.X,src.Y,src.Width,src.Height,GraphicsUnit.Pixel,attr);}
 g.InterpolationMode=old;
}
void DrawWeaponIconVector(Graphics g,float x,float y,string k,Color c,float scale=1f){var st=g.Save();g.TranslateTransform(x,y);g.ScaleTransform(scale,scale);using(var p=new Pen(c,1.7f))using(var b=new SolidBrush(c)){p.StartCap=LineCap.Round;p.EndCap=LineCap.Round;p.LineJoin=LineJoin.Round;
 if(k=="ship"||k=="sleeper"){g.FillPolygon(b,k=="sleeper"?new[]{new PointF(10,1),new PointF(15,8),new PointF(19,15),new PointF(13,13),new PointF(10,19),new PointF(7,13),new PointF(1,15),new PointF(5,8)}:new[]{new PointF(10,1),new PointF(13,7),new PointF(20,14),new PointF(14,15),new PointF(13,20),new PointF(7,20),new PointF(6,15),new PointF(0,14),new PointF(7,7)}); using(var tail=new Pen(Color.FromArgb(120,c),1.5f)){g.DrawLine(tail,8,21,8,23);g.DrawLine(tail,12,21,12,23);}} else if(k=="heat"){g.FillPolygon(b,new[]{new PointF(11,0),new PointF(13,7),new PointF(17,5),new PointF(18,13),new PointF(14,19),new PointF(6,19),new PointF(2,13),new PointF(5,6),new PointF(8,10)});} else if(k=="rocket"){g.FillPolygon(b,new[]{new PointF(10,4),new PointF(16,3),new PointF(15,9),new PointF(8,16),new PointF(5,13)});g.DrawPolygon(p,new[]{new PointF(4,10),new PointF(3,15),new PointF(8,16)});g.DrawLine(p,4,17,1,20);g.DrawLine(p,7,18,5,21);}
 else if(k=="drone"){g.DrawPolygon(p,new[]{new PointF(10,3),new PointF(15,7),new PointF(13,15),new PointF(10,19),new PointF(7,15),new PointF(5,7)});g.FillPolygon(b,new[]{new PointF(4,8),new PointF(0,13),new PointF(5,13)});g.FillPolygon(b,new[]{new PointF(16,8),new PointF(20,13),new PointF(15,13)});g.FillEllipse(b,8,7,4,4);}
 else if(k=="laser"||k=="entropy"){g.DrawLine(p,2,19,17,4);g.DrawLine(p,5,20,20,5);if(k=="entropy"){g.DrawArc(p,3,3,14,14,30,260);}else{g.DrawLine(p,15,2,15,8);g.DrawLine(p,12,5,18,5);}}
 else if(k=="blast"){g.DrawEllipse(p,3,3,14,14);g.DrawEllipse(p,7,7,6,6);g.DrawLine(p,10,0,10,3);g.DrawLine(p,10,17,10,20);g.DrawLine(p,0,10,3,10);g.DrawLine(p,17,10,20,10);}
 else if(k=="gun"){g.DrawLine(p,3,17,17,3);g.DrawLine(p,7,19,19,7);g.DrawRectangle(p,3,12,6,6);}
 else {g.DrawEllipse(p,4,4,12,12);g.DrawLine(p,10,0,10,6);g.DrawLine(p,10,14,10,20);g.DrawLine(p,0,10,6,10);g.DrawLine(p,14,10,20,10);}
 }g.Restore(st);}
 Color ClassFrame(string name,Color fallback){if(String.IsNullOrEmpty(name))return fallback;if(name.StartsWith("Sleepless ",StringComparison.OrdinalIgnoreCase))return Color.FromArgb(251,77,104);if(name.StartsWith("Awakened ",StringComparison.OrdinalIgnoreCase))return Color.FromArgb(95,185,132);if(name.StartsWith("Emergent ",StringComparison.OrdinalIgnoreCase))return Color.FromArgb(155,151,174);return fallback;}
bool DrawPortrait(Graphics g,Hit v,int y,Color c){
 string n=v.Target??"";int id;
 if(!npcIds.TryGetValue(n,out id))return false;
 Image img;if(!portraits.TryGetValue(id,out img)){img=LoadArt("npc-"+id+".png");portraits[id]=img;}if(img==null)return false;
 Color frame=ClassFrame(n,c);bool big=n.StartsWith("Sleepless ",StringComparison.OrdinalIgnoreCase);
 Round(g,new RectangleF(15,y+3,36,34),6,Color.FromArgb(65,frame));var st=g.Save();using(var path=new GraphicsPath()){path.AddRectangle(new RectangleF(17,y+5,32,30));g.SetClip(path);
 using(var a=new System.Drawing.Imaging.ImageAttributes()){var mat=new System.Drawing.Imaging.ColorMatrix();mat.Matrix00=1.13f;mat.Matrix11=1.13f;mat.Matrix22=1.13f;mat.Matrix40=.07f;mat.Matrix41=.07f;mat.Matrix42=.09f;a.SetColorMatrix(mat);g.InterpolationMode=InterpolationMode.HighQualityBicubic;g.DrawImage(img,new Rectangle(17,y+5,32,30),0,0,img.Width,img.Height,GraphicsUnit.Pixel,a);}
 }g.Restore(st);Outline(g,new RectangleF(15.5f,y+3.5f,35,33),5,frame);
 if(big){Outline(g,new RectangleF(13.5f,y+1.5f,39,37),6,Color.FromArgb(130,frame));if(tentacles!=null){g.DrawImage(tentacles,new Rectangle(13,y+1,40,9));var b=g.Save();g.TranslateTransform(53,y+39);g.RotateTransform(180);g.DrawImage(tentacles,new Rectangle(0,0,40,9));g.Restore(b);}using(var br=new SolidBrush(frame)){g.FillPolygon(br,new[]{new PointF(13,y+9),new PointF(10,y+3),new PointF(19,y+6)});g.FillPolygon(br,new[]{new PointF(53,y+9),new PointF(56,y+3),new PointF(47,y+6)});}}
 return true;
}
void ImpactSprite(Graphics g,int index,RectangleF dest,float opacity){if(impacts==null)return;var st=g.Save();g.InterpolationMode=InterpolationMode.HighQualityBicubic;int sw=impacts.Width/2,sh=impacts.Height/2;using(var a=new System.Drawing.Imaging.ImageAttributes()){var mat=new System.Drawing.Imaging.ColorMatrix();mat.Matrix33=opacity;a.SetColorMatrix(mat);g.DrawImage(impacts,Rectangle.Round(dest),(index%2)*sw,(index/2)*sh,sw,sh,GraphicsUnit.Pixel,a);}g.Restore(st);}
void ArtImpact(Graphics g,Hit v,string kind,int width,int y,bool detail,double age){
 if(v.Miss)return;float pulse=age>=0&&age<1.6?(float)Math.Sin(Math.PI*Math.Min(1,age/1.6)):0;
 if(v.Out&&kind=="entropy"){int frame=pulse>.65?1:0;float dw=64+3*pulse,dh=detail?30:42;ImpactSprite(g,frame,new RectangleF(width-91,y+(detail?-4:-1),dw,dh),.73f+.27f*pulse);}
 else if(!v.Out){ImpactSprite(g,2,new RectangleF(width-98,y+2,29+4*pulse,34),.75f+.25f*pulse);if(pulse>.33)ImpactSprite(g,3,new RectangleF(width-76,y+20,15,16),pulse*.6f);}
}
void Impact(Graphics g,Hit v,string kind,int width,int y,bool detail,double age){
 if(v.Miss)return;float energy=(age>=0&&age<1.8)?(float)Math.Sin(Math.PI*Math.Min(1,age/1.8)):0;
 float x=width-94,cy=y+(detail?12:19),right=width-13;
 if(v.Out&&kind=="entropy"){
  float gap=detail?8.2f:12.5f;float squeeze=3.0f*energy;float top=cy-gap+squeeze,bottom=cy+gap-squeeze;
  Color jaw=Color.FromArgb((int)(125+115*energy),160,91,222),tooth=Color.FromArgb((int)(110+140*energy),210,169,255);
  using(var p=new Pen(jaw,1.25f))using(var b=new SolidBrush(tooth)){
   p.StartCap=LineCap.Round;p.EndCap=LineCap.Round;
   g.DrawBezier(p,x+2,cy-2,x+7,top-5,right-10,top-5,right-3,top);
   g.DrawBezier(p,x+2,cy+2,x+7,bottom+5,right-10,bottom+5,right-3,bottom);
   for(int i=0;i<4;i++){float tx=x+10+i*8;g.FillPolygon(b,new[]{new PointF(tx,top-1),new PointF(tx+4,top-1),new PointF(tx+2,top+3+energy)});g.FillPolygon(b,new[]{new PointF(tx,bottom+1),new PointF(tx+4,bottom+1),new PointF(tx+2,bottom-3-energy)});}
   if(energy>.05){using(var aura=new Pen(Color.FromArgb((int)(95*energy),165,95,255),4))g.DrawArc(aura,x-1,cy-gap-3,15,2*gap+6,115,130);}
  }
 }else if(!v.Out){
  Color scratch=Color.FromArgb((int)(105+130*energy),255,69,105);
  using(var p=new Pen(scratch,1.6f))using(var b=new SolidBrush(Color.FromArgb((int)(100+125*energy),205,29,76))){
   p.StartCap=LineCap.Round;p.EndCap=LineCap.Round;
   for(int i=0;i<3;i++){float sx=x+i*5+2,sy=cy-8+i*2;g.DrawBezier(p,sx,sy,sx+3,sy+3,sx+5,sy+8,sx+2,sy+13);}
   if(energy>.15){for(int i=0;i<3;i++)g.FillEllipse(b,x-1+i*6,cy+5+i*3*energy,2+energy,2+energy);}
  }
 }
}
bool DrawActualWeapon(Graphics g,string name,int x,int y){int id;if(String.IsNullOrEmpty(name)||!weaponIds.TryGetValue(name,out id))return false;Image im;if(!weaponImages.TryGetValue(id,out im)){im=LoadArt("weapon-"+id+".png");weaponImages[id]=im;}if(im==null)return false;Round(g,new RectangleF(x,y,18,18),3,Color.FromArgb(110,accent));g.DrawImage(im,new Rectangle(x+1,y+1,16,16));Outline(g,new RectangleF(x+.5f,y+.5f,17,17),3,Color.FromArgb(155,accent));return true;}
int DamageKind(string weapon){
 string s=(weapon??"").ToLowerInvariant();
 if(s.Contains("phantasmata")||s.Contains("praedormitan"))return 4;
 if(s.Contains("scourge")||s.Contains("vespa")||s.Contains("hornet")||s.Contains("wasp")||s.Contains("warden"))return 0;
 if(s.Contains("inferno")||s.Contains("ogre")||s.Contains("hobgoblin")||s.Contains("hammerhead")||s.Contains("garde"))return 1;
 if(s.Contains("mjolnir")||s.Contains("acolyte")||s.Contains("infiltrator")||s.Contains("praetor")||s.Contains("curator"))return 2;
 if(s.Contains("nova")||s.Contains("warrior")||s.Contains("valkyrie")||s.Contains("berserker")||s.Contains("bouncer"))return 3;
 if(s.Contains("laser")||s.Contains("scorch")||s.Contains("conflagration")||s.Contains("multifrequency")||s.Contains("radio"))return 5;
 return -1;
}
void DamageSprite(Graphics g,int index,RectangleF dest,float opacity){if(damageArt==null||index<0||index>3)return;var st=g.Save();g.InterpolationMode=InterpolationMode.HighQualityBicubic;int sw=damageArt.Width/2,sh=damageArt.Height/2;using(var a=new System.Drawing.Imaging.ImageAttributes()){var mat=new System.Drawing.Imaging.ColorMatrix();mat.Matrix33=opacity;a.SetColorMatrix(mat);g.DrawImage(damageArt,Rectangle.Round(dest),(index%2)*sw,(index/2)*sh,sw,sh,GraphicsUnit.Pixel,a);}g.Restore(st);}
void WindowButton(Graphics g,Rectangle bounds,float glow,Color c,string label){
 var rr=new RectangleF(bounds.X,bounds.Y,bounds.Width,bounds.Height);
 if(glow>.02f)Round(g,new RectangleF(rr.X-1,rr.Y-1,rr.Width+2,rr.Height+2),5,Color.FromArgb((int)(70*glow),c));
 Round(g,rr,4,Color.FromArgb(31+(int)(24*glow),18+(int)(12*glow),44+(int)(20*glow)));
 Outline(g,new RectangleF(rr.X+.5f,rr.Y+.5f,rr.Width-1,rr.Height-1),4,Color.FromArgb(145+(int)(110*glow),c));
 TextAt(g,label,rr,13,glow>.25f?Color.White:c,true,false,true);
}
sealed class ArchiveColors:ProfessionalColorTable {
 public override Color ToolStripDropDownBackground{get{return Color.FromArgb(25,15,39);}}
 public override Color MenuBorder{get{return Color.FromArgb(166,99,231);}}
 public override Color MenuItemSelected{get{return Color.FromArgb(74,38,103);}}
 public override Color MenuItemBorder{get{return Color.FromArgb(206,145,255);}}
 public override Color ImageMarginGradientBegin{get{return ToolStripDropDownBackground;}}
 public override Color ImageMarginGradientMiddle{get{return ToolStripDropDownBackground;}}
 public override Color ImageMarginGradientEnd{get{return ToolStripDropDownBackground;}}
 public override Color SeparatorDark{get{return Color.FromArgb(85,51,117);}}
}
void ChooseArchive(int index){try{var txt=archive.ExportText(index);var path=archive.Export(index);if(path==null){exportLabel="\u041d\u0435\u0442 \u0431\u043e\u0451\u0432";}else{try{Clipboard.SetText(txt);exportLabel="\u0413\u043e\u0442\u043e\u0432\u043e";}catch{exportLabel="TXT \u0433\u043e\u0442\u043e\u0432";}}}catch{exportLabel="\u041e\u0448\u0438\u0431\u043a\u0430";}exportTime=DateTime.UtcNow;Invalidate();}
void ShowHistoryMenu(){if(historyMenu!=null&&historyMenu.Visible){historyMenu.Close();return;}if(historyMenu!=null){historyMenu.Dispose();historyMenu=null;}var menu=new ContextMenuStrip();historyMenu=menu;menu.Renderer=new ToolStripProfessionalRenderer(new ArchiveColors());menu.BackColor=Color.FromArgb(25,15,39);menu.ForeColor=white;menu.Font=new Font("Segoe UI",9);menu.ShowImageMargin=false;var titles=archive.Titles();for(int i=0;i<titles.Length;i++){int idx=i;var item=new ToolStripMenuItem(titles[i]);item.ForeColor=white;item.Click+=(s,e)=>ChooseArchive(idx);menu.Items.Add(item);}if(titles.Length==0){var empty=new ToolStripMenuItem("\u041d\u0435\u0442 \u0437\u0430\u0432\u0435\u0440\u0448\u0451\u043d\u043d\u044b\u0445 \u0431\u043e\u0451\u0432");empty.Enabled=false;menu.Items.Add(empty);}else if(titles.Length>1){menu.Items.Add(new ToolStripSeparator());var all=new ToolStripMenuItem("\u0412\u044b\u0433\u0440\u0443\u0437\u0438\u0442\u044c \u0432\u0441\u0435 "+titles.Length+" \u0431\u043e\u044f");all.ForeColor=white;all.Click+=(s,e)=>ChooseArchive(-1);menu.Items.Add(all);}var rect=HistoryRect();menu.Show(this,new Point(rect.X,rect.Bottom));}
void MissFooter(Graphics g,int width,int height){int x=width<500?78:11;if(width<500)HistoryButton(g);float max=width-x-120;float sz=max<150?6.7f:8f;string p="\u041f\u0440\u043e\u043c\u0430\u0445\u0438: ",a="\u0442\u0432\u043e\u0438 "+missesOut,b="\u0432\u0440\u0430\u0433\u0438 "+missesIn;
 using(var f=new Font("Segoe UI",sz,FontStyle.Bold))using(var format=new StringFormat(StringFormat.GenericTypographic)){float xx=x,yy=height-15f;float tw=g.MeasureString(p+a+b,f,1000,format).Width+22;Round(g,new RectangleF(x-4,height-17,Math.Min(width-x-120,tw+8),16),4,Color.FromArgb(25,18,38));Outline(g,new RectangleF(x-3.5f,height-16.5f,Math.Min(width-x-121,tw+7),15),4,Color.FromArgb(150,207,181,232));using(var br=new SolidBrush(white))g.DrawString(p,f,br,xx,yy,format);xx+=g.MeasureString(p,f,1000,format).Width+3;using(var br=new SolidBrush(green))g.DrawString(a,f,br,xx,yy,format);xx+=g.MeasureString(a,f,1000,format).Width+10;using(var br=new SolidBrush(red))g.DrawString(b,f,br,xx,yy,format);}}
void HistoryButton(Graphics g){var r=HistoryRect();if(r.IsEmpty)return;Round(g,r,5,Color.FromArgb(48+(int)(32*archiveGlow),28+(int)(20*archiveGlow),68+(int)(30*archiveGlow)));Outline(g,new RectangleF(r.X+.5f,r.Y+.5f,r.Width-1,r.Height-1),5,Color.FromArgb(165+(int)(90*archiveGlow),accent));using(var p=new Pen(Color.FromArgb(229,212,255),1.2f)){float cx=r.X+10,cy=r.Y+r.Height/2;g.DrawLine(p,cx,cy-5,cx,cy+3);g.DrawLine(p,cx-3,cy,cx,cy+3);g.DrawLine(p,cx+3,cy,cx,cy+3);g.DrawLine(p,cx-4,cy+5,cx+4,cy+5);}string label=(DateTime.UtcNow-exportTime).TotalSeconds<3?exportLabel:"\u0410\u0440\u0445\u0438\u0432";TextAt(g,label,new RectangleF(r.X+19,r.Y,r.Width-21,r.Height),7.4f,white,true,false,true);}
void NeutIndicator(Graphics g,int width){
 DateTime now=DateTime.UtcNow;var ns=reader.Neuts.Where(n=>n.T>=reset&&n.T<=now.AddSeconds(3)&&n.T>=now.AddSeconds(-12)).ToList();
 bool active=ns.Count>0;double val=active?ns.Sum(n=>n.Amount):0;double age=active?(now-ns.Max(n=>n.T)).TotalSeconds:99;
 float flash=active&&age>=0&&age<2?(float)(1-age/2):0;
 int available=Math.Min(125,Math.Max(76,width-178));int x=(width-available)/2+6;Color gold=Color.FromArgb(255,189,74);Color tint=active?Color.FromArgb(255,221,145):Color.FromArgb(115,100,132);
 if(active){Round(g,new RectangleF(x,35,available,20),5,Color.FromArgb(36,24,16));Outline(g,new RectangleF(x+.5f,35.5f,available-1,19),5,Color.FromArgb((int)(210+45*flash),gold));}
 string label=active?("-"+val.ToString("0.#",CultureInfo.InvariantCulture)+" GJ"):"NEUT -";float tw;
 using(var font=new Font("Segoe UI",8,FontStyle.Bold))tw=Math.Min(available-23,g.MeasureString(label,font).Width+1);
 float iconX=x+(available-(17+tw))/2;
 DamageSprite(g,2,new RectangleF(iconX,36,17,17),active?1f:.3f);
 TextAt(g,label,new RectangleF(iconX+17,34,tw,22),8,tint,true,false,true);
}
void VisualType(Graphics g,Hit v,string kind,int type,int width,int y,double age){
 if(type<0||v.Miss||kind=="entropy")return;
 float pulse=age>=0&&age<1.6?(float)Math.Sin(Math.PI*Math.Min(1,age/1.6)):0;
 if(v.Out){
  if(type==4||type==5){DamageSprite(g,type==4?0:2,new RectangleF(width-100,y+8,23,23),.9f);DamageSprite(g,type==4?3:1,new RectangleF(width-79,y+8,23,23),.95f);}
  else DamageSprite(g,type,new RectangleF(width-98-2*pulse,y+3,35+4*pulse,35+4*pulse),.88f+.12f*pulse);
 }else{
  if(type==4||type==5){DamageSprite(g,type==4?0:2,new RectangleF(width-76,y+23,15,15),1);DamageSprite(g,type==4?3:1,new RectangleF(width-60,y+23,15,15),1);}
  else DamageSprite(g,type,new RectangleF(width-73,y+22,17,17),1);
 }
}
void DrawSmallWeapon(Graphics g,float x,float y,string k){
 var st=g.Save();g.TranslateTransform(x,y);g.ScaleTransform(.82f,.82f);
 Color bright=Color.FromArgb(231,218,250);Color hot=Color.FromArgb(192,144,255);
 using(var p=new Pen(bright,2.1f))using(var b=new SolidBrush(bright))using(var a=new SolidBrush(hot)){
 p.StartCap=LineCap.Round;p.EndCap=LineCap.Round;p.LineJoin=LineJoin.Round;
 if(k=="rocket"){g.FillPolygon(b,new[]{new PointF(18,1),new PointF(17,8),new PointF(8,16),new PointF(4,12),new PointF(12,3)});g.FillPolygon(a,new[]{new PointF(4,13),new PointF(1,20),new PointF(8,17)});g.DrawLine(p,3,10,1,13);g.DrawLine(p,10,17,7,20);}
 else if(k=="drone"){g.FillPolygon(b,new[]{new PointF(1,4),new PointF(8,7),new PointF(10,3),new PointF(12,7),new PointF(19,4),new PointF(16,12),new PointF(12,14),new PointF(10,18),new PointF(8,14),new PointF(4,12)});g.FillEllipse(a,8,7,4,4);}
 else if(k=="entropy"){g.DrawLine(p,10,1,10,19);g.DrawArc(p,3,2,14,9,10,290);g.DrawArc(p,3,9,14,9,190,290);g.FillEllipse(a,8,8,4,4);}
 else if(k=="laser"){g.DrawLine(p,1,17,17,1);g.DrawLine(p,5,19,19,5);g.FillEllipse(a,12,1,6,6);}
 else if(k=="gun"){g.DrawLine(p,4,15,18,3);g.DrawLine(p,8,18,20,7);g.FillPolygon(b,new[]{new PointF(3,10),new PointF(10,17),new PointF(6,20),new PointF(0,14)});}
 else if(k=="blast"){g.DrawEllipse(p,3,3,14,14);g.DrawEllipse(p,7,7,6,6);g.DrawLine(p,10,0,10,3);g.DrawLine(p,10,17,10,20);g.DrawLine(p,0,10,3,10);g.DrawLine(p,17,10,20,10);}
 else {g.DrawEllipse(p,3,3,14,14);g.DrawLine(p,10,0,10,6);g.DrawLine(p,10,14,10,20);g.DrawLine(p,0,10,6,10);g.DrawLine(p,14,10,20,10);}
 }g.Restore(st);
}
 Rectangle FollowRect(){int w=ClientSize.Width>=500?121:88;return new Rectangle(ClientSize.Width-w-8,ClientSize.Height-18,w,16);}
 bool ViewingHistory(){return three?laneScroll.Any(n=>n>0):scroll>0;}
 void DrawFollow(Graphics g,bool live){
  var r=FollowRect();bool past=ViewingHistory();bool hover=r.Contains(PointToClient(Cursor.Position));
  Color c=past?Color.FromArgb(255,199,100):Color.FromArgb(105,239,170);
  Round(g,r,5,past?Color.FromArgb(hover?80:54,39,19):Color.FromArgb(16,hover?66:43,38));
  Outline(g,new RectangleF(r.X+.5f,r.Y+.5f,r.Width-1,r.Height-1),5,Color.FromArgb(hover?255:185,c));
  if(past){using(var p=new Pen(c,1.3f)){float cx=r.X+10,cy=r.Y+8;g.DrawLine(p,cx,cy-5,cx,cy+4);g.DrawLine(p,cx-3,cy+1,cx,cy+4);g.DrawLine(p,cx+3,cy+1,cx,cy+4);}}
  else Egg(g,r.X+4,r.Y+1,live);
  string label=past?"\u0418\u0421\u0422\u041e\u0420\u0418\u042f":r.Width>100?"\u0421\u0412\u0415\u0416\u0418\u0415 \u0421\u041e\u0411\u042b\u0422\u0418\u042f":"\u0421\u0412\u0415\u0416\u0418\u0415";
  TextAt(g,label,new RectangleF(r.X+19,r.Y,r.Width-23,r.Height),7.2f,c,true,false,true);
 }
void Egg(Graphics g,float x,float y,bool live){
 float pulse=live?(float)(.65+.35*Math.Sin(DateTime.UtcNow.TimeOfDay.TotalSeconds*3.1)):.2f;
 using(var glow=new SolidBrush(Color.FromArgb((int)(30+50*pulse),accent)))g.FillEllipse(glow,x-3,y-2,18,17);
 using(var eggpath=new GraphicsPath()){eggpath.AddBezier(new PointF(x+6,y),new PointF(x+15,y+4),new PointF(x+14,y+13),new PointF(x+6,y+14));eggpath.AddBezier(new PointF(x+6,y+14),new PointF(x-2,y+13),new PointF(x-3,y+4),new PointF(x+6,y));eggpath.CloseFigure();
 using(var br=new PathGradientBrush(eggpath)){br.CenterColor=Color.FromArgb(live?235:115,live?154:75,live?255:160);br.SurroundColors=new[]{Color.FromArgb(45,22,62)};br.CenterPoint=new PointF(x+4,y+6);g.FillPath(br,eggpath);}
 using(var p=new Pen(Color.FromArgb(195,accent),.8f))g.DrawPath(p,eggpath);
 using(var p=new Pen(Color.FromArgb(200,20,7,32),.9f)){g.DrawBezier(p,x+6,y+1,x+1,y+4,x+11,y+7,x+6,y+13);g.DrawLine(p,x+5,y+5,x+1,y+6);g.DrawLine(p,x+8,y+8,x+11,y+10);}
 }
}
void DrawRow(Graphics g,int width,int y,Hit v,bool isPinned,int critCount){
 Color c=v.Out?green:red;double age=(DateTime.UtcNow-v.T).TotalSeconds;
 Round(g,new RectangleF(7,y,width-21,40),6,isPinned?(v.Out?Color.FromArgb(18,64,43):Color.FromArgb(75,21,34)):Color.FromArgb(32,22,47));
 if(age>=0&&age<2)Round(g,new RectangleF(7,y,width-21,40),6,Color.FromArgb((int)(30*(1-age/2)),c));
 Round(g,new RectangleF(8,y+7,3,26),1.5f,c);
 Round(g,new RectangleF(15,y+3,36,34),6,Color.FromArgb(56,c));Outline(g,new RectangleF(15.5f,y+3.5f,35,33),6,Color.FromArgb(205,c));Outline(g,new RectangleF(7.5f,y+.5f,width-22,39),6,Color.FromArgb(80,c));if(isPinned){float beat=(float)(.5+.5*Math.Sin(DateTime.UtcNow.TimeOfDay.TotalSeconds*5));Outline(g,new RectangleF(6.5f,y-.5f,width-20,41),6,Color.FromArgb(170+(int)(85*beat),v.Out?105:255,v.Out?235:96,v.Out?153:60));Outline(g,new RectangleF(9.5f,y+2.5f,width-26,35),5,Color.FromArgb(140,255,190,88));DamageSprite(g,3,new RectangleF(width-103,y+1,36,36),.55f+.4f*beat);}
 string kind=Kind(v.Source);if(!DrawPortrait(g,v,y,c))DrawWeaponIcon(g,19,y+6,v.Out?(kind=="drone"?"drone":"ship"):"sleeper",Color.White,1.28f);
 DrawWeaponIconVector(g,54,y+4,v.Out?"target":"sleeper",c,.68f);TextAt(g,v.Target??"?",new RectangleF(72,y+2,width-170,20),9.6f,white,true);
 string weapon=String.IsNullOrEmpty(v.Source)?"\u041e\u0440\u0443\u0434\u0438\u0435 \u00b7 \u0442\u0438\u043f \u043d\u0435 \u0443\u043a\u0430\u0437\u0430\u043d":v.Source;
 if(!DrawActualWeapon(g,v.Source,54,y+20))DrawSmallWeapon(g,54,y+21,kind);TextAt(g,weapon,new RectangleF(76,y+20,width-174,17),8f,white);
 string lower=(v.Source??"").ToLowerInvariant();
 int type=DamageKind(v.Source);
 bool detail=v.Critical||(!v.Out&&type>=0);ArtImpact(g,v,kind,width,y,detail,age);VisualType(g,v,kind,type,width,y,age);
 TextAt(g,v.Miss?"\u041f\u0420\u041e\u041c\u0410\u0425":v.Amount.ToString("N0"),new RectangleF(width-99,y+1,(v.Out&&kind=="entropy"&&!v.Miss)?70:85,detail?23:38),v.Miss?8:12,c,true,true);
 if(v.Critical){DrawWeaponIcon(g,width-75,y+24,"critical",Color.FromArgb(255,215,112),.5f);TextAt(g,isPinned?(critCount>1?"\u041a\u0420\u0418\u0422 x"+critCount:"\u041a\u0420\u0418\u0422"):"\u041a\u0420\u0418\u0422",new RectangleF(width-62,y+22,48,16),7.5f,Color.FromArgb(255,215,112),true,true);}

}
void SourcePortrait(Graphics g,Hit v,int y,int size,Color c){
 string name=v.Source??"";int id;Image im=null;
 if(weaponIds.TryGetValue(name,out id)){if(!weaponImages.TryGetValue(id,out im)){im=LoadArt("weapon-"+id+".png");weaponImages[id]=im;}}
 int bx=15,by=y+(40-size)/2;Round(g,new RectangleF(bx,by,size,size),5,Color.FromArgb(42,c));
 if(im!=null){g.InterpolationMode=InterpolationMode.HighQualityBicubic;g.DrawImage(im,new Rectangle(bx+2,by+2,size-4,size-4));}
 else DrawWeaponIcon(g,bx+4,by+4,Kind(name)=="drone"?"drone":Kind(name),white,(size-8)/24f);
 Outline(g,new RectangleF(bx+.5f,by+.5f,size-1,size-1),5,Color.FromArgb(185,c));
}
void TargetThumb(Graphics g,Hit v,int x,int y,int size,Color c){
 int id;Image im=null;string n=v.Target??"";
 if(npcIds.TryGetValue(n,out id)){if(!portraits.TryGetValue(id,out im)){im=LoadArt("npc-"+id+".png");portraits[id]=im;}}
 if(im!=null){g.DrawImage(im,new Rectangle(x,y,size,size));Outline(g,new RectangleF(x+.5f,y+.5f,size-1,size-1),2,ClassFrame(n,c));}
 else DrawWeaponIconVector(g,x,y,"target",c,size/22f);
}
void DrawCompactRow(Graphics g,int width,int y,Hit v,bool isPinned,int critCount){
 Color c=v.Out?green:red;double age=(DateTime.UtcNow-v.T).TotalSeconds;bool narrow=width<190;
 Round(g,new RectangleF(7,y,width-21,40),6,isPinned?(v.Out?Color.FromArgb(21,62,43):Color.FromArgb(75,21,34)):Color.FromArgb(32,22,47));
 Round(g,new RectangleF(8,y+7,3,26),1.5f,c);Outline(g,new RectangleF(7.5f,y+.5f,width-22,39),6,Color.FromArgb(isPinned?240:95,isPinned?Color.FromArgb(255,195,91):c));
 if(isPinned){float beat=(float)(.5+.5*Math.Sin(DateTime.UtcNow.TimeOfDay.TotalSeconds*5));Outline(g,new RectangleF(5.5f,y-.5f,width-18,41),6,Color.FromArgb(120+(int)(90*beat),255,175,75));}
 string kind=Kind(v.Source);int size=narrow?29:35;int tx=15+size+4;int thumb=v.Out?15:0;
 if(v.Out)SourcePortrait(g,v,y,size,c);else if(!DrawPortrait(g,v,y,c))DrawWeaponIcon(g,20,y+7,"sleeper",white,1.1f);
 if(v.Out)TargetThumb(g,v,tx,y+3,thumb,c);
 string target=(v.Target??"?");if(narrow)target=target.Replace("Awakened ","Awk. ").Replace("Sleepless ","Sleepl. ").Replace("Emergent ","Emg. ");
 int critReserve=v.Critical?32:0;int nameX=tx+(v.Out?thumb+3:4);TextAt(g,target,new RectangleF(nameX,y+1,Math.Max(25,width-nameX-14-critReserve),19),narrow?8.2f:8.8f,white,true);
 if(v.Critical)TextAt(g,"\u041a\u0420\u0418\u0422",new RectangleF(width-49,y+1,35,17),7,Color.FromArgb(255,215,112),true,true);
 string source=String.IsNullOrEmpty(v.Source)?"\u041e\u0440\u0443\u0434\u0438\u0435":v.Source.Replace("Veles Heavy Entropic Disintegrator","Veles Entropic").Replace("Caldari Navy ","CN ").Replace("Federation Navy ","FN ").Replace(" Missile","").Replace("Guristas ","Gur. ");
 int aw=narrow?38:61;int right=width-14-aw;int dtype=DamageKind(v.Source);int effectW=17;
 int sx=tx;
 if(!v.Out){if(!DrawActualWeapon(g,v.Source,tx,y+19))DrawSmallWeapon(g,tx,y+21,kind);sx=tx+20;}
 TextAt(g,source,new RectangleF(sx,y+19,Math.Max(12,right-sx-effectW),19),narrow?7.5f:8f,muted);
 if(!v.Miss){
 if(v.Out&&kind=="entropy")ImpactSprite(g,age>=0&&age<1?1:0,new RectangleF(right-12,y+15,aw+14,25),.8f);
 else if(!v.Out)ImpactSprite(g,2,new RectangleF(right-20,y+19,19,18),.9f);
 else if(dtype>=0&&dtype<=3)DamageSprite(g,dtype,new RectangleF(right-20,y+19,19,18),1);
 else if(dtype==4||dtype==5)DamageSprite(g,dtype==4?0:2,new RectangleF(right-20,y+19,19,18),1);
 }
 TextAt(g,v.Miss?"\u041c\u0418\u041c\u041e":v.Amount.ToString("N0"),new RectangleF(right,y+17,aw,22),v.Miss?7.5f:11.5f,c,true,true);
}
void DrawColumns(Graphics g,int width,int height,bool live){
 int capacity=Rows3();DateTime now=DateTime.UtcNow;
 string[] labels={"\u0414\u0420\u041e\u041d\u042b","\u041d\u0410\u041d\u0415\u0421\u0401\u041d\u041d\u042b\u0419 \u0423\u0420\u041e\u041d","\u041f\u041e\u041b\u0423\u0427\u0415\u041d\u041d\u042b\u0419 \u0423\u0420\u041e\u041d"};
 for(int lane=0;lane<3;lane++){
  int left=width/4;int x=lane==0?0:lane==1?left:left+(width-left)/2;int edge=lane==2?width:lane==0?left:left+(width-left)/2;int cw=edge-x;var st=g.Save();g.TranslateTransform(x,0);
  using(var p=new Pen(Color.FromArgb(95,accent),1))g.DrawLine(p,cw-1,59,cw-1,height-18);
  Color hc=lane==2?red:green;float tw;using(var ff=new Font("Segoe UI",8.5f,FontStyle.Bold))tw=Math.Min(cw-38,g.MeasureString(labels[lane],ff).Width);float titleX=(cw-tw-19)/2;DrawWeaponIcon(g,titleX,62,lane==0?"drone":lane==1?"gun":"critical",hc,.68f);TextAt(g,labels[lane],new RectangleF(titleX+19,59,tw+2,21),8.5f,hc,true,false,true);
  double secs=lane==0?4:15;
  var critical=reader.Hits.Where(h=>h.Critical&&!h.Miss&&h.T>=reset&&h.T>=now.AddSeconds(-secs)&&h.T<=now.AddSeconds(3)&&LaneOf(h)==lane).OrderByDescending(h=>h.Amount).ThenByDescending(h=>h.T).ToList();
  Hit pin=critical.FirstOrDefault();var history=lanes[lane].Where(h=>!Object.ReferenceEquals(h,pin)).ToList();int rows=Math.Max(0,capacity-(pin!=null?1:0));var shown=history.Skip(Math.Min(laneScroll[lane],Math.Max(0,history.Count-rows))).Take(rows).Reverse().ToList();if(pin!=null)shown.Insert(0,pin);
  int y=81+(pin==null?Math.Max(0,capacity-shown.Count)*44:0);
  foreach(var v in shown){DrawCompactRow(g,cw,y,v,Object.ReferenceEquals(v,pin),critical.Count);y+=44;}
  if(shown.Count==0)TextAt(g,"\u041d\u0435\u0442 \u0441\u043e\u0431\u044b\u0442\u0438\u0439",new RectangleF(10,84,cw-20,25),9,muted,false,false,true);
  int max=Math.Max(0,lanes[lane].Count-capacity),track=Math.Max(1,height-100),thumb=Math.Min(track,Math.Max(14,track*capacity/Math.Max(1,lanes[lane].Count)));int ty=81+(max==0?0:(int)((track-thumb)*(1-Math.Min(laneScroll[lane],max)/(double)max)));
  Round(g,new RectangleF(cw-13,81,7,track),3.5f,Color.FromArgb(65,49,82));Round(g,new RectangleF(cw-13,ty,7,thumb),3.5f,accent);g.Restore(st);
 }
 MissFooter(g,width,height);
}
protected override void OnPaint(PaintEventArgs e){
 base.OnPaint(e);int width=ClientSize.Width,height=ClientSize.Height;Graphics g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
 using(var grad=new LinearGradientBrush(new Rectangle(0,0,width,height),Color.FromArgb(15,8,25),Color.FromArgb(33,14,49),LinearGradientMode.ForwardDiagonal))g.FillRectangle(grad,0,0,width,height);
using(var line=new LinearGradientBrush(new Rectangle(0,0,width,3),Color.FromArgb(73,24,112),Color.FromArgb(219,141,255),LinearGradientMode.Horizontal))g.FillRectangle(line,0,0,width,3);
Fill(g,new RectangleF(0,3,width,29),Color.FromArgb(37,21,55));if(tentacles!=null){var imode=g.InterpolationMode;g.InterpolationMode=InterpolationMode.HighQualityBicubic;g.DrawImage(tentacles,new Rectangle(0,0,width,Math.Min(57,(int)(width*.192f))));g.InterpolationMode=imode;}
if(!small&&tentacles!=null){
 var state=g.Save();g.TranslateTransform(width,height);g.RotateTransform(180);g.InterpolationMode=InterpolationMode.HighQualityBicubic;
 using(var attr=new System.Drawing.Imaging.ImageAttributes()){var mat=new System.Drawing.Imaging.ColorMatrix();mat.Matrix33=.78f;attr.SetColorMatrix(mat);g.DrawImage(tentacles,new Rectangle(0,0,width,Math.Min(45,(int)(width*.15f))),0,0,tentacles.Width,tentacles.Height,GraphicsUnit.Pixel,attr);}g.Restore(state);
}using(var pen=new Pen(Color.FromArgb(66,accent),1)){g.DrawLine(pen,0,32,width,32);g.DrawLine(pen,0,57,width,57);g.DrawLine(pen,2,57,2,height-10);g.DrawLine(pen,width-3,57,width-3,height-10);}
 TextAt(g,"ENTROPY HUD",new RectangleF(0,3,width,26),10,white,true,false,true);float click=(float)Math.Max(0,1-(DateTime.UtcNow-resetClick).TotalSeconds/.6);float glow=Math.Min(1,resetGlow+click);if(glow>.02f)Round(g,new RectangleF(width-68,33,60,24),6,Color.FromArgb((int)(60*glow),accent));Round(g,new RectangleF(width-65,35,54,20),5,Color.FromArgb(55+(int)(44*glow),34+(int)(21*glow),76+(int)(53*glow)));Outline(g,new RectangleF(width-64.5f,35.5f,53,19),5,Color.FromArgb(155+(int)(100*glow),accent));if(tentacles!=null){
 g.DrawImage(tentacles,new Rectangle(width-66,34,56,10));
 var flip=g.Save();g.TranslateTransform(width-10,56);g.RotateTransform(180);g.DrawImage(tentacles,new Rectangle(0,0,56,10));g.Restore(flip);
}
using(var pen=new Pen(Color.FromArgb(190,201,138,255),1.1f)){g.DrawLine(pen,width-67,39,width-67,51);g.DrawLine(pen,width-9,39,width-9,51);}
TextAt(g,click>.3f?"OK":"RESET",new RectangleF(width-65,34,54,22),7.5f,glow>.3f?Color.FromArgb(255,235,255):white,true,false,true);var mb=ModeRect();Round(g,new RectangleF(mb.X,mb.Y,mb.Width,mb.Height),5,Color.FromArgb(47+(int)(32*modeGlow),27+(int)(20*modeGlow),64+(int)(44*modeGlow)));Outline(g,new RectangleF(mb.X+.5f,mb.Y+.5f,mb.Width-1,mb.Height-1),5,Color.FromArgb(175+(int)(80*modeGlow),accent));
using(var pen=new Pen(Color.FromArgb(238,212,255),1.2f)){if(three){g.DrawRectangle(pen,mb.X+6,mb.Y+6,12,11);g.DrawLine(pen,mb.X+8,mb.Y+9,mb.X+16,mb.Y+9);g.DrawLine(pen,mb.X+8,mb.Y+13,mb.X+16,mb.Y+13);}else{g.DrawRectangle(pen,mb.X+5,mb.Y+6,4,11);g.DrawRectangle(pen,mb.X+11,mb.Y+6,4,11);g.DrawRectangle(pen,mb.X+17,mb.Y+6,4,11);}}
string modeLabel=mb.Width>80?(three?"\u041c\u0430\u043b\u044b\u0439 HUD":"\u0411\u043e\u043b\u044c\u0448\u043e\u0439 HUD"):(three?"HUD -":"HUD +");TextAt(g,modeLabel,new RectangleF(mb.X+23,mb.Y,mb.Width-25,mb.Height),7.8f,white,true,false,true);if(width>=500||three)HistoryButton(g);WindowButton(g,MinRect(),minGlow,accent,small?"+":"\u2212");WindowButton(g,CloseRect(),closeGlow,red,"\u00d7");
 bool live=last!=DateTime.MinValue&&(DateTime.UtcNow-last).TotalSeconds<15;string stamp=start==DateTime.MinValue?"--:--":(live?DateTime.UtcNow-start:last-start).ToString(@"mm\:ss");
 using(var b=new SolidBrush(live?green:muted))g.FillEllipse(b,12,42,6,6);
 TextAt(g,"\u0411\u041e\u0419 "+stamp,new RectangleF(22,33,110,24),9.5f,white,true);NeutIndicator(g,width);
 if(small)return;if(three){float scale=ColumnScale();if(scale<1){var state=g.Save();g.TranslateTransform(0,59);g.ScaleTransform(scale,scale);g.TranslateTransform(0,-59);DrawColumns(g,(int)(width/scale),(int)(59+(height-59)/scale),live);g.Restore(state);}else DrawColumns(g,width,height,live);DrawFollow(g,live);return;}
 var nowCrit=DateTime.UtcNow;var incomingCrits=reader.Hits.Where(h=>h.Critical&&!h.Out&&!h.Miss&&h.T>=reset&&h.T>=nowCrit.AddSeconds(-15)&&h.T<=nowCrit.AddSeconds(3)).OrderByDescending(h=>h.Amount).ThenByDescending(h=>h.T).ToList();
 Hit pinned=incomingCrits.FirstOrDefault();var history=feed.Where(h=>!Object.ReferenceEquals(h,pinned)).ToList();int regularRows=Math.Max(0,Rows()-(pinned!=null?1:0));
 var shown=history.Skip(Math.Min(scroll,Math.Max(0,history.Count-regularRows))).Take(regularRows).Reverse().ToList();if(pinned!=null)shown.Insert(0,pinned);
 int y=59+(pinned==null?Math.Max(0,Rows()-shown.Count)*44:0);foreach(Hit v in shown){
 bool isPinned=Object.ReferenceEquals(v,pinned);
 DrawRow(g,width,y,v,isPinned,incomingCrits.Count);
 y+=44;
 }
 using(var grip=new Pen(muted,1)){for(int j=4;j<=10;j+=3)g.DrawLine(grip,width-j,height-2,width-2,height-j);} if(feed.Count==0)TextAt(g,"\u041e\u0436\u0438\u0434\u0430\u043d\u0438\u0435 \u0431\u043e\u0435\u0432\u044b\u0445 \u0441\u043e\u0431\u044b\u0442\u0438\u0439",new RectangleF(14,75,width-28,25),10,muted);
  int maxScroll=Math.Max(0,feed.Count-Rows());int trackH=Math.Max(1,height-78);int thumbH=Math.Min(trackH,Math.Max(14,trackH*Rows()/Math.Max(1,feed.Count)));int thumbY=59+(maxScroll==0?0:(int)((trackH-thumbH)*(1-Math.Min(scroll,maxScroll)/(double)maxScroll)));
 Round(g,new RectangleF(width-13,59,7,trackH),3.5f,Color.FromArgb(65,49,82));Round(g,new RectangleF(width-13,thumbY,7,thumbH),3.5f,accent);
 MissFooter(g,width,height);
 DrawFollow(g,live);
 }
}

static class Program {
 [STAThread] static int Main(string[] args) {
  if(args.Length>0&&(args[0]=="--export"||args[0]=="--export-one")){var rr=new LogReader();rr.Refresh();var aa=new FightArchive();aa.Update(rr.Hits,rr.Neuts,DateTime.UtcNow,rr.FileName);return aa.Export(args[0]=="--export-one"?0:-1)==null?10:0;}if(args.Length>0&&args[0]=="--test"){
   string s="[ 2000.01.01 00:00:00 ] (combat) <color=0xff00ffff><b>123</b> <localized hint=\"Awakened Defender\">Awakened Defender*</localized> - <localized hint=\"Example Missile\">Example Missile*</localized>";
   Hit h=LogReader.Parse(s);if(h==null||!h.Out||h.Amount!=123||h.Target!="Awakened Defender")return 2; if(!LogReader.Parse(s+" - \u0421\u043e\u043a\u0440\u0443\u0448\u0438\u043b").Critical||LogReader.Parse(s+" - \u041f\u043e\u043f\u0430\u043b").Critical)return 8;
   Hit q=LogReader.Parse(s.Replace("ff00ffff","ffcc0000"));if(q==null||q.Out)return 3;
   if(LogReader.Parse(s+" нейтрализовано 20 ГДж")!=null)return 4;
   var miss=LogReader.Parse("[ 2000.01.01 00:00:00 ] (combat) Emergent Defender*: промах мимо вашего корабля");if(miss==null||miss.Out||!miss.Miss)return 6;
   var ownMiss=LogReader.Parse("[ 2000.01.01 00:00:00 ] (combat) Ваше орудие <localized hint=\"Federation Navy Ogre\">Federation Navy Ogre* промахнулось мимо <localized hint=\"Awakened Defender\">Awakened Defender*");if(ownMiss==null||!ownMiss.Out||!ownMiss.Miss||ownMiss.Target!="Awakened Defender")return 7;
   var testDrain=LogReader.ParseNeut("[ 2000.01.01 00:00:00 ] (combat) <color=0xffe57f7f><b>42 \u0413\u0414\u0436</b><color=0x77ffffff><font size=10> \u044d\u043d\u0435\u0440\u0433\u0438\u0438 \u043d\u0435\u0439\u0442\u0440\u0430\u043b\u0438\u0437\u043e\u0432\u0430\u043d\u043e </font>");if(testDrain==null||testDrain.Amount!=42)return 9;Console.WriteLine("PASS synthetic parser checks");return 0;
  }
  Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);bool first;using(var mutex=new System.Threading.Mutex(true,@"Local\EntropyHUD",out first)){if(!first)return 0;var hud=new Hud();hud.LoadLayout(); if(args.Length==5&&args[0]=="--bounds"){int x,y,w,h;if(int.TryParse(args[1],out x)&&int.TryParse(args[2],out y)&&int.TryParse(args[3],out w)&&int.TryParse(args[4],out h)){var area=Screen.FromPoint(new Point(x,y)).WorkingArea;int wide=Math.Min(area.Width,Math.Max(480,w));hud.Bounds=new Rectangle(Math.Max(area.Left,Math.Min(x,area.Right-wide)),Math.Max(area.Top,Math.Min(y,area.Bottom-Math.Max(160,h))),wide,Math.Max(160,h));}} Application.Run(hud);return 0;}
 }
}
