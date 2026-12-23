import sys, os, json, random
from PySide6.QtWidgets import (QApplication,QMainWindow,QWidget,QVBoxLayout,QHBoxLayout,
    QPushButton,QTableWidget,QTableWidgetItem,QFileDialog,QMessageBox,QLabel,QDoubleSpinBox,
    QGraphicsView,QGraphicsScene,QHeaderView,QSpinBox,QComboBox,QLineEdit,QGroupBox,QFormLayout)
from PySide6.QtGui import QBrush,QPen,QColor,QPainter
from PySide6.QtCore import Qt
from dxf_io import load_dxf_polygons, export_nesting_dxf
from nesting import run_nesting
from report import create_pdf

class MainWindow(QMainWindow):
    def __init__(self):
        super().__init__()
        self.setWindowTitle("ASNesting – Plasma Edition")
        self.resize(1250,820)
        self.parts=[]; self.sheets=[]; self.results=[]; self.unplaced=[]
        root=QWidget(); self.setCentralWidget(root); layout=QVBoxLayout(root)
        title=QLabel("ASNesting  |  DXF NESTING ZA PLAZMA REZANJE")
        title.setStyleSheet("font-size:22px;font-weight:bold;padding:8px;color:#173b5e")
        layout.addWidget(title)
        top=QHBoxLayout()
        self.import_btn=QPushButton("Uvezi DXF")
        self.import_btn.clicked.connect(self.import_dxf); top.addWidget(self.import_btn)
        self.add_sheet_btn=QPushButton("Dodaj lim"); self.add_sheet_btn.clicked.connect(self.add_sheet); top.addWidget(self.add_sheet_btn)
        self.load_btn=QPushButton("Otvori projekat"); self.load_btn.clicked.connect(self.open_project); top.addWidget(self.load_btn)
        self.save_btn=QPushButton("Sačuvaj projekat"); self.save_btn.clicked.connect(self.save_project); top.addWidget(self.save_btn)
        self.run_btn=QPushButton("POKRENI AUTOMATSKI NESTING"); self.run_btn.setStyleSheet("font-weight:bold;background:#1f7a55;color:white;padding:8px")
        self.run_btn.clicked.connect(self.run); top.addWidget(self.run_btn)
        self.pdf_btn=QPushButton("Izvezi PDF"); self.pdf_btn.clicked.connect(self.export_pdf); top.addWidget(self.pdf_btn)
        self.dxf_btn=QPushButton("IZVEZI NESTING DXF"); self.dxf_btn.clicked.connect(self.export_dxf); top.addWidget(self.dxf_btn)
        layout.addLayout(top)
        tables=QHBoxLayout()
        left=QVBoxLayout(); left.addWidget(QLabel("DXF POZICIJE – količine"))
        self.parts_table=QTableWidget(0,4); self.parts_table.setHorizontalHeaderLabels(["Naziv","Kontura","Količina","Površina mm²"])
        self.parts_table.horizontalHeader().setSectionResizeMode(QHeaderView.Stretch); left.addWidget(self.parts_table)
        right=QVBoxLayout(); right.addWidget(QLabel("DOSTUPNI LIMOVI"))
        self.sheets_table=QTableWidget(0,6); self.sheets_table.setHorizontalHeaderLabels(["Naziv","Širina mm","Visina mm","Debljina mm","Materijal","Količina"])
        self.sheets_table.horizontalHeader().setSectionResizeMode(QHeaderView.Stretch); right.addWidget(self.sheets_table)
        tables.addLayout(left,3); tables.addLayout(right,4); layout.addLayout(tables,3)
        settings=QGroupBox("Tehnološki parametri plazme"); form=QFormLayout(settings)
        self.kerf=self.spin(1.5,0.1,20,0.1); self.gap=self.spin(3,0,100,0.5); self.margin=self.spin(10,0,200,1); self.step=self.spin(10,1,100,1); self.angle_step=self.spin(15,1,90,1)
        form.addRow("Širina reza – kerf (mm):",self.kerf); form.addRow("Razmak pozicija (mm):",self.gap)
        form.addRow("Margina lima (mm):",self.margin); form.addRow("Korak pretrage (mm):",self.step); form.addRow("Korak rotacije (stepeni):",self.angle_step)
        layout.addWidget(settings)
        self.status=QLabel("Spremno. Uvezite DXF pozicije i unesite raspoložive limove.")
        layout.addWidget(self.status)
        self.scene=QGraphicsScene(); self.view=QGraphicsView(self.scene); self.view.setMinimumHeight(250)
        self.view.setRenderHint(QPainter.Antialiasing); layout.addWidget(self.view,2)
        self.setStyleSheet("QPushButton{padding:7px} QTableWidget{gridline-color:#cbd5df}")
    def spin(self,val,mi,ma,step):
        x=QDoubleSpinBox(); x.setRange(mi,ma); x.setValue(val); x.setSingleStep(step); x.setDecimals(2); return x
    def import_dxf(self):
        paths,_=QFileDialog.getOpenFileNames(self,"Odaberi DXF fajlove","","DXF (*.dxf)")
        for path in paths:
            try:
                polys,warnings=load_dxf_polygons(path)
                for i,p in enumerate(polys):
                    color="#%02x%02x%02x"%(random.randint(60,210),random.randint(60,210),random.randint(60,210))
                    self.parts.append({"name":os.path.basename(path)+(f" [{i+1}]" if len(polys)>1 else ""),"polygon":p,"qty":1,"color":color})
                if warnings: QMessageBox.warning(self,"Upozorenje","\n".join(warnings))
            except Exception as e: QMessageBox.warning(self,"DXF greška",f"{path}\n{e}")
        self.refresh()
    def add_sheet(self):
        self.sheets.append({"name":f"Lim {len(self.sheets)+1}","width":3000,"height":1500,"thickness":3,"material":"Čelik","qty":1})
        self.refresh()
    def refresh(self):
        self.parts_table.setRowCount(len(self.parts))
        for r,p in enumerate(self.parts):
            vals=[p["name"],"Zatvorena kontura",str(p["qty"]),f"{p['polygon'].area:.1f}"]
            for c,v in enumerate(vals):
                it=QTableWidgetItem(v); self.parts_table.setItem(r,c,it)
            self.parts_table.item(r,2).setFlags(Qt.ItemIsSelectable|Qt.ItemIsEnabled|Qt.ItemIsEditable)
        self.sheets_table.setRowCount(len(self.sheets))
        for r,s in enumerate(self.sheets):
            vals=[s["name"],str(s["width"]),str(s["height"]),str(s["thickness"]),s["material"],str(s["qty"])]
            for c,v in enumerate(vals): self.sheets_table.setItem(r,c,QTableWidgetItem(v))
    def sync_tables(self):
        for r,p in enumerate(self.parts):
            try: p["qty"]=max(1,int(self.parts_table.item(r,2).text()))
            except: p["qty"]=1
        for r,s in enumerate(self.sheets):
            try:
                s["width"]=float(self.sheets_table.item(r,1).text()); s["height"]=float(self.sheets_table.item(r,2).text())
                s["thickness"]=float(self.sheets_table.item(r,3).text()); s["material"]=self.sheets_table.item(r,4).text()
                s["qty"]=max(1,int(self.sheets_table.item(r,5).text()))
            except: pass
    def run(self):
        self.sync_tables()
        if not self.parts or not self.sheets:
            QMessageBox.information(self,"Nedostaju podaci","Prvo uvezite DXF i dodajte najmanje jedan format lima."); return
        self.status.setText("Optimizacija je u toku…")
        QApplication.processEvents()
        self.results,self.unplaced=run_nesting(self.parts,self.sheets,self.margin.value(),max(self.gap.value(),self.kerf.value()),self.step.value(),angle_step=self.angle_step.value())
        self.draw_results()
        util=sum(x["used_area"] for x in self.results)/sum(x["total_area"] for x in self.results)*100 if self.results else 0
        self.status.setText(f"Završeno: {len(self.results)} iskorištenih limova | iskorištenje zbirno {util:.2f}% | neraspoređeno: {len(self.unplaced)} | rotacija: {self.angle_step.value():g}°")
    def draw_results(self):
        self.scene.clear()
        if not self.results: return
        r=self.results[0]; sh=r["sheet"]; scale=min(900/float(sh["width"]),400/float(sh["height"]))
        self.scene.addRect(0,0,float(sh["width"])*scale,float(sh["height"])*scale,QPen(Qt.black),QBrush(QColor("#e8edf2")))
        for p in r["placed"]:
            poly=p["polygon"]; pts=[(x*scale,y*scale) for x,y in poly.exterior.coords]
            from PySide6.QtGui import QPolygonF
            from PySide6.QtCore import QPointF
            qpoly=QPolygonF([QPointF(x,y) for x,y in pts])
            self.scene.addPolygon(qpoly,QPen(Qt.black,0.7),QBrush(QColor(p["color"])))
        self.view.fitInView(self.scene.itemsBoundingRect(),Qt.KeepAspectRatio)
    def export_dxf(self):
        if not self.results:
            QMessageBox.information(self,"Nema rezultata","Prvo pokrenite automatski nesting.")
            return
        folder=QFileDialog.getExistingDirectory(self,"Odaberi mapu za DXF fajlove")
        if not folder:
            return
        try:
            for i,result in enumerate(self.results,1):
                name=f"ASNesting_lim_{i:02d}.dxf"
                path=os.path.join(folder,name)
                export_nesting_dxf(path,result)
            QMessageBox.information(self,"DXF izvoz",f"Uspješno izvezeno {len(self.results)} DXF fajlova u:\\n{folder}\\n\\nSvaki fajl predstavlja jedan lim. Sloj LIM je granica lima, a REZANJE su konture dijelova.")
        except Exception as e:
            QMessageBox.critical(self,"Greška pri DXF izvozu",str(e))
    def export_pdf(self):
        if not self.results:
            QMessageBox.information(self,"Nema rezultata","Prvo pokrenite nesting."); return
        path,_=QFileDialog.getSaveFileName(self,"Sačuvaj PDF izvještaj","ASNesting_izvjestaj.pdf","PDF (*.pdf)")
        if path:
            create_pdf(path,self.results,self.unplaced,self.kerf.value(),self.gap.value(),self.margin.value())
            QMessageBox.information(self,"PDF","Izvještaj je uspješno sačuvan.")
    def save_project(self):
        self.sync_tables()
        path,_=QFileDialog.getSaveFileName(self,"Sačuvaj projekat","projekat.asn.json","ASNesting (*.json)")
        if not path:return
        data={"parts":[{"name":p["name"],"qty":p["qty"],"color":p["color"],"wkt":p["polygon"].wkt} for p in self.parts],"sheets":self.sheets,
              "params":{"kerf":self.kerf.value(),"gap":self.gap.value(),"margin":self.margin.value(),"step":self.step.value(),"angle_step":self.angle_step.value()}}
        with open(path,"w",encoding="utf-8") as f: json.dump(data,f,ensure_ascii=False,indent=2)
    def open_project(self):
        from shapely import wkt
        path,_=QFileDialog.getOpenFileName(self,"Otvori projekat","","ASNesting (*.json)")
        if not path:return
        try:
            with open(path,encoding="utf-8") as f:d=json.load(f)
            self.parts=[{"name":p["name"],"qty":p["qty"],"color":p["color"],"polygon":wkt.loads(p["wkt"])} for p in d["parts"]]
            self.sheets=d["sheets"]; self.refresh()
            for k,widget in [("kerf",self.kerf),("gap",self.gap),("margin",self.margin),("step",self.step),("angle_step",self.angle_step)]:
                widget.setValue(d["params"].get(k,widget.value()))
        except Exception as e: QMessageBox.warning(self,"Greška",str(e))

if __name__=="__main__":
    app=QApplication(sys.argv); win=MainWindow(); win.show(); sys.exit(app.exec())
