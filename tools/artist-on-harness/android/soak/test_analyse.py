"""Entirely local synthetic fixtures. This test never calls adb."""
import unittest, csv, contextlib, io, tempfile, json, time
from pathlib import Path
from soak import HEADER, ORDER, analyse
class AnalysisTests(unittest.TestCase):
    def fixture(self,folder,windows=120,bug=None,window=450):
        root=Path(folder)
        with (root/"raw.csv").open("w",newline="", encoding="utf-8") as f:
            w=csv.writer(f)
            w.writerow(HEADER.split(","))
            for i in range(windows+1):
                elapsed=i*15
                phase=max(i-1,0)//(window//15)
                age=elapsed-phase*window
                mode=ORDER[phase]
                target=30 if mode=="full" or age<=60 else 20 if age<=180 else 15
                if bug=="target":target=30
                n=target*15 if i else 0
                w.writerow([1797680000000+elapsed*1000,elapsed,phase+1,mode,age,15 if i else 0,target,n,n,
                    target if i else 0,target if i else 0,83,0,(60000+age*1000)%111158,1,280+i//5,80,100,2,2,0,2340,1080])
        tag="completed reason=complete" if windows*15==4*window else "aborted reason=focus"
        (root/"run.status").write_text(f"ON_SOAK run=1797680000000 state={tag} phase={phase+1} window={window} samples={windows} elapsed={elapsed} batteryDeciC=304 thermal=0 plugged=2\n")
    def test_abba(self):
        with tempfile.TemporaryDirectory(dir=Path(__file__).parent) as tmp,contextlib.redirect_stdout(io.StringIO()):
            self.fixture(tmp)
            analyse(Path(tmp))
            stats=json.loads((Path(tmp)/'summary.json').read_text())
            self.assertEqual(stats['comparison']['worldRenderReductionPct_180to450'],50.0)
            self.assertEqual(stats['comparison']['medianMatchedTrackDeltaMs'],0)
            self.assertAlmostEqual(stats['rates']['adaptive_all']['worldFps'],18.333)
            self.assertAlmostEqual(stats['fullRun']['seconds'],1800)
            self.assertTrue(stats['passed'])
    def test_twenty(self):
        with tempfile.TemporaryDirectory(dir=Path(__file__).parent) as tmp,contextlib.redirect_stdout(io.StringIO()):
            self.fixture(tmp,80,window=300)
            analyse(Path(tmp))
            stats=json.loads((Path(tmp)/'summary.json').read_text())
            self.assertTrue(stats['passed'])
            self.assertEqual(stats['comparison']['worldRenderReductionPct_180to300'],50.0)
            self.assertEqual(stats['rates']['adaptive_all']['worldFps'],20)
    def test_interrupt(self):
        with tempfile.TemporaryDirectory(dir=Path(__file__).parent) as tmp,contextlib.redirect_stdout(io.StringIO()):
            self.fixture(tmp,21)
            with self.assertRaises(SystemExit):analyse(Path(tmp))
            self.assertFalse(json.loads((Path(tmp)/'summary.json').read_text())['passed'])
    def test_missed_limits(self):
        with tempfile.TemporaryDirectory(dir=Path(__file__).parent) as tmp,contextlib.redirect_stdout(io.StringIO()):
            self.fixture(tmp,bug="target")
            with self.assertRaises(SystemExit):analyse(Path(tmp))
            self.assertIn("target",str(json.loads((Path(tmp)/'summary.json').read_text())['problems']))
if __name__=='__main__':
    unittest.main()
