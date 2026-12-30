// Real WinForms message loop; no Form.Load, SQL, scanner or scale ports.
using System;using System.Diagnostics;using System.Reflection;using System.Threading;using System.Threading.Tasks;using System.Windows.Forms;
using FormType=Weigh_Chemical_LVL.Frm.Weigh_Chemical;
class StabilityCountdownTests
{
 const BindingFlags Flags=BindingFlags.Instance|BindingFlags.NonPublic;static FormType form;static int checks,failures;
 static void Check(bool ok,string text){checks++;if(!ok){failures++;Console.WriteLine("FAIL: "+text);}}
 static void Cancel(bool value){typeof(FormType).GetField("_cancelWeighing",Flags).SetValue(form,value);}
 static decimal Tolerance(string unit){return (decimal)typeof(FormType).GetMethod("GetStabilityToleranceKg",BindingFlags.Static|BindingFlags.NonPublic).Invoke(null,new object[]{unit});}
 static Task<bool> Wait(int seconds,int scale,decimal initial,decimal min,decimal max){return (Task<bool>)typeof(FormType).GetMethod("_Cho_On_Dinh",Flags).Invoke(form,new object[]{seconds,scale,initial,Tolerance(scale==1?form.display_Unit1:form.display_Unit2),min,max});}
 static long Pump(Task job){var sw=Stopwatch.StartNew();while(!job.IsCompleted&&sw.ElapsedMilliseconds<10000){Application.DoEvents();Thread.Sleep(1);}if(!job.IsCompleted)throw new Exception("Countdown test timed out");job.GetAwaiter().GetResult();Application.DoEvents();return sw.ElapsedMilliseconds;}
 [STAThread]static int Main()
 {
  Exception error=null;form=new FormType();var handle=form.Handle;Control.CheckForIllegalCrossThreadCalls=true;
  form.BeginInvoke(new Action(()=>{try
  {
   form.display_Can1="1.500";form.display_Unit1="KG";form.display_Can2="1500.0";form.display_Unit2="G";
   Check(Tolerance("KG")==0.001m&&Tolerance("G")==0.001m,"Both scales use the agreed 1g stability threshold");
   foreach(int seconds in new[]{0,1,3}){var clock=Stopwatch.StartNew();var job=Wait(seconds,1,1.5m,1.4m,1.6m);Pump(job);long ms=clock.ElapsedMilliseconds;Console.WriteLine("Countdown configured="+seconds+" elapsedMs="+ms);Check(job.Result&&ms>=seconds*1000-100&&ms<seconds*1000+(seconds==0?300:700),"Countdown waits exactly the configured seconds: "+seconds);}
   using(var timer=new System.Windows.Forms.Timer{Interval=100}){timer.Tick+=(s,e)=>{timer.Stop();form.display_Can1="1.502";};timer.Start();var job=Wait(1,1,1.5m,1.4m,1.6m);Pump(job);Check(!job.Result,"2g KG drift cancels countdown even within Min-Max");}
   form.display_Can1="1.500";
   using(var timer=new System.Windows.Forms.Timer{Interval=100}){timer.Tick+=(s,e)=>{timer.Stop();form.display_Can2="1502.0";};timer.Start();var job=Wait(1,2,1.5m,1.4m,1.6m);Pump(job);Check(!job.Result,"2g gram drift cancels countdown");}
   form.display_Can2="1500.0";
   using(var timer=new System.Windows.Forms.Timer{Interval=100}){timer.Tick+=(s,e)=>{timer.Stop();Cancel(true);};timer.Start();var clock=Stopwatch.StartNew();var job=Wait(3,1,1.5m,1.4m,1.6m);Pump(job);Check(!job.Result&&clock.ElapsedMilliseconds<700,"Cancel interrupts countdown promptly");Cancel(false);}
   form.display_Can1="1.300";var outside=Wait(0,1,1.3m,1.4m,1.6m);Pump(outside);Check(!outside.Result,"Below Min cannot pass zero-second countdown");
   form.display_Can1="1.700";outside=Wait(1,1,1.7m,1.4m,1.6m);Pump(outside);Check(!outside.Result,"Above Max cannot pass countdown");
   form.display_Can1="";var invalid=Wait(0,1,1.5m,1.4m,1.6m);Pump(invalid);Check(!invalid.Result,"Missing live reading cannot be called stable");
   form.display_Can1="0.4";form.display_Unit1="G";var tiny=Wait(0,1,0.0004m,0.0004m,0.0004m);Pump(tiny);Check(tiny.Result,"0.4g remains valid without rounding to zero");
   form.display_Can1="1500.0";using(var timer=new System.Windows.Forms.Timer{Interval=100}){timer.Tick+=(s,e)=>{timer.Stop();form.display_Can1="1501.0";};timer.Start();var edge=Wait(1,1,1.5m,1.4m,1.6m);Pump(edge);Check(edge.Result,"Exactly 1g movement remains within agreed threshold");}
   Console.WriteLine("Stability/countdown: "+checks+" checks; failures="+failures);
  }catch(Exception ex){error=ex;}finally{Application.ExitThread();}}));
  try{Application.Run();if(error!=null)throw error;return failures==0?0:1;}finally{typeof(FormType).GetMethod("KeepAwake",Flags).Invoke(form,new object[]{false});form.Dispose();}
 }
}
