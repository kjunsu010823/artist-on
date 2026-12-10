# Opens a Workbench model, waits until its diagram tab is on screen, then exports it as Workbench draws it.
# Runs as a Workbench script (without --quit-when-done); workbench.sh closes Workbench once the log says done.
#   ERD_MWB = model   ERD_PNG = output png   ERD_SVG / ERD_PDF = optional outputs   ERD_LOG = log file
import grt, mforms, os, traceback

MWB, PNG, LOGF = (os.environ[k] for k in ("ERD_MWB", "ERD_PNG", "ERD_LOG"))
PDF = os.environ.get("ERD_PDF")
SVG = os.environ.get("ERD_SVG")
LOG = open(LOGF, "w", encoding="utf-8")
def log(*a):
    LOG.write(" ".join(str(x) for x in a) + "\n"); LOG.flush()

state = {"tries": 0}

def export():
    state["tries"] += 1
    try:
        r = grt.modules.Workbench.exportPNG(PNG)
        log("png", r, os.path.exists(PNG) and os.path.getsize(PNG))
        if SVG:
            log("svg", grt.modules.Workbench.exportSVG(SVG), os.path.exists(SVG) and os.path.getsize(SVG))
        if PDF:
            model = grt.root.wb.doc.physicalModels[0]
            log("pdf", grt.modules.WbPrinting.printToPDFFile(model.diagrams[0], PDF))
    except Exception:
        log(traceback.format_exc())
    log("done")
    LOG.close()
    return False   # Workbench is closed from outside (workbench.sh); exiting from here can hang it

try:
    grt.modules.Workbench.openModel(MWB)
    model = grt.root.wb.doc.physicalModels[0]
    log("opened", model.diagrams[0].name, "closed", model.diagrams[0].closed)
    mforms.Utilities.add_timeout(6.0, export)
except Exception:
    log(traceback.format_exc())
    LOG.close()
