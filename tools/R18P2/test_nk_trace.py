import unittest
from trace_analyse import parse, report, present, gate_alignment
H="NKTRACE\t1\t10000000\t321\tqpc\tverified\tcycles\t51\t10000\t10001\t10002\t1\t100\t8\t14\tfull\n"
def row(k,b,e=None,entry=1,frame=101,phase=3,logic=14,cpu=-1,method=-1,jit=-1,tid=51,gc=0,mem=-1):
 return f"R\t{k}\t{entry}\t{frame}\t{phase}\t{logic}\t{tid}\t{b}\t{b if e is None else e}\t{cpu}\t{method}\t{jit}\t{gc}\t0\t0\t{mem}\n"
def make(s):return H+s+f"END\t0\t1000002\t{len(s.splitlines())}\t0\t0\t60\t1\t1000000\t1000001\t1000002\n"
class Trace(unittest.TestCase):
 def test_separate_phases_from_two_edges(self):
  raw=row("root",10001,15001,phase=2)+row("go",17001,phase=2)+row("root",50000,80000)+row("scene",90000,160000)+row("root",280000,281000)+row("root",440000,441000)
  r=report(parse(make(raw)),20)
  self.assertEqual(r["distributions"]["1:boundary"]["count"],1)
  self.assertEqual(r["distributions"]["1:active"]["count"],2)
  h=r["hitches"][0]
  self.assertAlmostEqual(h["wall_ms"],23.0)
  self.assertAlmostEqual(h["main_known_union_ms"],10.0)
  self.assertAlmostEqual(h["outside_measured_spans_ms_not_idle"],13.0)
 def test_clock_requires_verified_windows_epoch(self):
  validate=parse(make(row("root",10001,15001)+row("root",300000,310000)))
  t="Application,ProcessID,SwapChainAddress,CPUStartQPC,DisplayedTime,MsGPUTime\nNewKOF.exe,321,0x1,10002,16.7,1.2\n"
  self.assertEqual(gate_alignment(validate,present(t,321)),"same_pid_qpc_cpu_start")
  source=make(row("root",10001,15001)+row("root",300000,310000)).replace("qpc\tverified", "monotonic\tunverified")
  with self.assertRaisesRegex(ValueError,"same-clock"):gate_alignment(parse(source),present(t,321))
 def test_no_inference_missing_counters(self):
  r=report(parse(make(row("root",10001,15001)+row("root",400000,401000))),30)
  h=r["hitches"][0]
  self.assertIsNone(h["root_thread_cycles"])
  self.assertIsNone(h["root_callback_jit_ms"])
  self.assertEqual(h["render_signals"],[])
 def test_nested_union_does_not_double_count(self):
  raw=row("root",10001,110001)+row("scene",20001,100001)+row("advance",30001,90001)+row("root",420001,480001)
  h=report(parse(make(raw)),35)["hitches"][0]
  self.assertAlmostEqual(h["main_known_union_ms"],10)
  self.assertAlmostEqual(h["by_kind_ms"]["advance"],6)
 def test_incomplete_or_bad_rows(self):
  raw=row("root",10001,15001)
  with self.assertRaises(ValueError):parse(H+raw)
  with self.assertRaises(ValueError):parse(make(row("root",15001,10001)))
  with self.assertRaises(ValueError):parse(make(raw).replace("END\t0", "END\t1"))
 def test_multiple_swapchains_require_selection(self):
  s="Application,ProcessID,SwapChainAddress,CPUStartQPC\nNewKOF.exe,321,0x1,11000\nNewKOF.exe,321,0x2,12000\n"
  with self.assertRaisesRegex(ValueError,"swapchain"):present(s,321)
  self.assertEqual(present(s,321,"0x2")[0]["qpc"],12000)
 def test_active_bands_not_pooled_into_opening(self):
  raw=row("root",10001,11001,logic=29)+row("root",20001,21001,logic=30)+row("root",32001,35001,logic=31)+row("root",40001,41001,logic=300)+row("root",57001,58001,logic=302)
  r=report(parse(make(raw)))
  self.assertEqual(r["active_logic_distributions"]["1:first_0_to_30"]["count"],1)
  self.assertEqual(r["active_logic_distributions"]["1:late_300_to_700"]["count"],1)
  self.assertNotIn("1:opening",r["distributions"])
 def test_other_pid_rejected(self):
  s="Application,ProcessID,SwapChainAddress,CPUStartQPC\nNewKOF.exe,999,0x1,11000\n"
  with self.assertRaisesRegex(ValueError,"PID"):present(s,321)
 def test_touching_early_edges_are_boundaries(self):
  raw=row("root",10001,12000,entry=0,phase=0)+row("start",30001,30001,phase=1)+row("entry",30002,40002,phase=1)+row("root",50001,53001,phase=2,logic=0)+row("root",230001,231001,phase=2,logic=0)
  r=report(parse(make(raw)),15)
  self.assertEqual(r["entry_setup_ms"]["1"], [1])
  self.assertEqual(r["distributions"]["1:opening"]["count"],1)
  self.assertEqual(r["distributions"]["0:boundary"]["count"],1)
if __name__=="__main__":unittest.main()
