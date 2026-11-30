"""Small vector description shared by the editable diagrams.net files and PDF proofs."""
import math
import os
import xml.etree.ElementTree as ET
from pathlib import Path

from reportlab.lib.colors import HexColor
from reportlab.lib.pagesizes import A4, landscape
from reportlab.pdfbase import pdfmetrics
from reportlab.pdfbase.ttfonts import TTFont
from reportlab.pdfgen.canvas import Canvas

ROOT = Path(__file__).resolve().parents[2]
W, H = 1040, 700
INK, GREEN, MUTED = '#193C34', '#246553', '#536B61'
LINE, PALE, PAPER, WHITE = '#BCCDC2', '#EAF1EB', '#F6F8F4', '#FFFFFF'


def fonts():
    directory = Path(os.environ.get('REMBURO_FONTS', '/usr/share/fonts/truetype/dejavu'))
    for name, file in [('Desk', 'DejaVuSans.ttf'), ('DeskBold', 'DejaVuSans-Bold.ttf')]:
        pdfmetrics.registerFont(TTFont(name, str(directory / file)))
    pdfmetrics.registerFontFamily('Desk', normal='Desk', bold='DeskBold', italic='Desk', boldItalic='DeskBold')


class Scene:
    def __init__(self, name):
        self.name, self.ops = name, []

    def box(self, x, y, w, h, text='', fill=WHITE, edge=LINE, size=13,
            bold=False, align='center', color=INK, radius=3):
        op = dict(id=str(2+len(self.ops)), type='box', x=x, y=y, w=w, h=h,
                  text=text, fill=fill, edge=edge, size=size, bold=bold, align=align, color=color, radius=radius)
        self.ops.append(op)
        return op['id']

    def label(self, x, y, w, h, text, size=13, bold=False, color=INK, align='left'):
        return self.box(x,y,w,h,text,None,None,size,bold,align,color,0)

    def arrow(self, points, source=None, target=None):
        self.ops.append(dict(id=str(2+len(self.ops)), type='edge', points=points, source=source, target=target))

    def frame(self, number, title, caption):
        self.label(26,11,610,20,'РЕМБЮРО   /   ПРОЕКТНАЯ ДОКУМЕНТАЦИЯ',12,True,GREEN)
        self.label(26,35,860,44,title,29,True)
        self.label(26,78,950,22,caption,13,color=MUTED)
        self.box(905,24,104,36,number,PALE,None,14,True,color=GREEN,radius=8)


def wrap(text, font, size, width):
    lines=[]
    for para in text.split('\n'):
        line=''
        for word in para.split(' '):
            s = (line + ' ' + word).strip()
            if line and pdfmetrics.stringWidth(s,font,size)>width:
                lines.append(line); line=word
            else: line=s
        lines.append(line)
    return lines


def draw_scene(c, scene):
    pw,ph = landscape(A4); c.setPageSize((pw,ph)); c.saveState(); c.scale(pw/W,ph/H)
    for o in scene.ops:
        if o['type']=='edge':
            pts=o['points']; c.setLineWidth(1.6); c.setStrokeColor(HexColor(GREEN)); c.setFillColor(HexColor(GREEN))
            for (x,y),(u,v) in zip(pts,pts[1:]): c.line(x,H-y,u,H-v)
            (x,y),(u,v)=pts[-2:]; a=math.atan2(y-v,u-x); path=c.beginPath(); path.moveTo(u,H-v)
            for ang in (a+2.72,a-2.72): path.lineTo(u+9*math.cos(ang),H-v+9*math.sin(ang))
            path.close(); c.drawPath(path,fill=1,stroke=0); continue
        x,y,w,h = (o[k] for k in ('x','y','w','h'))
        if o['fill']: c.setFillColor(HexColor(o['fill']))
        if o['edge']: c.setStrokeColor(HexColor(o['edge'])); c.setLineWidth(.9)
        if o['fill'] or o['edge']: c.roundRect(x,H-y-h,w,h,o['radius'],int(bool(o['edge'])),int(bool(o['fill'])))
        if not o['text']: continue
        font='DeskBold' if o['bold'] else 'Desk'; size=o['size']; pad=7 if o['fill'] else 2
        lines=wrap(o['text'],font,size,w-2*pad)
        while (len(lines)*size*1.23>h+2 or any(pdfmetrics.stringWidth(s,font,size)>w-2*pad+1 for s in lines)) and size>8:
            size-=.5; lines=wrap(o['text'],font,size,w-2*pad)
        c.setFillColor(HexColor(o['color'])); c.setFont(font,size)
        yy=H-y-h/2+len(lines)*size*1.23/2-size
        for line in lines:
            if o['align']=='left': c.drawString(x+pad,yy,line)
            elif o['align']=='right': c.drawRightString(x+w-pad,yy,line)
            else: c.drawCentredString(x+w/2,yy,line)
            yy-=size*1.23
    c.restoreState(); c.showPage()


def export(scenes, target):
    target.parent.mkdir(parents=True,exist_ok=True)
    c=Canvas(str(target.with_suffix('.pdf')),pagesize=landscape(A4),invariant=True); c.setTitle('РемБюро / '+target.stem)
    book=ET.Element('mxfile',{'host':'app.diagrams.net','compressed':'false'})
    for num,scene in enumerate(scenes,1):
        draw_scene(c,scene)
        tab=ET.SubElement(book,'diagram',{'name':scene.name,'id':f'page-{num}'})
        model=ET.SubElement(tab,'mxGraphModel',{'page':'1','pageScale':'1','pageWidth':str(W),'pageHeight':str(H),'grid':'0','guides':'1'})
        root=ET.SubElement(model,'root'); ET.SubElement(root,'mxCell',{'id':'0'}); ET.SubElement(root,'mxCell',{'id':'1','parent':'0'})
        for o in scene.ops:
            if o['type']=='box':
                style=f"rounded={int(bool(o['radius']))};arcSize=5;whiteSpace=wrap;html=0;align={o['align']};verticalAlign=middle;fontFamily=DejaVu Sans;fontSize={o['size']};fontStyle={int(o['bold'])};fontColor={o['color']};fillColor={o['fill'] or 'none'};strokeColor={o['edge'] or 'none'};spacing=3;"
                cell=ET.SubElement(root,'mxCell',{'id':o['id'],'value':o['text'],'style':style,'parent':'1','vertex':'1'})
                ET.SubElement(cell,'mxGeometry',dict(x=str(o['x']),y=str(o['y']),width=str(o['w']),height=str(o['h']),**{'as':'geometry'}))
            else:
                st='edgeStyle=none;rounded=0;endArrow=block;endFill=1;strokeWidth=1.6;strokeColor='+GREEN+';'
                attrs={'id':o['id'],'parent':'1','edge':'1'}; pts=o['points']
                for key,p,k in [('source',pts[0],'exit'),('target',pts[-1],'entry')]:
                    if o[key]:
                        shape=next(v for v in scene.ops if v['id']==o[key]); attrs[key]=o[key]
                        st+=f"{k}X={(p[0]-shape['x'])/shape['w']:.3f};{k}Y={(p[1]-shape['y'])/shape['h']:.3f};{k}Perimeter=0;"
                attrs['style']=st; cell=ET.SubElement(root,'mxCell',attrs); geo=ET.SubElement(cell,'mxGeometry',{'relative':'1','as':'geometry'})
                for p,name in [(pts[0],'sourcePoint'),(pts[-1],'targetPoint')]: ET.SubElement(geo,'mxPoint',{'x':str(p[0]),'y':str(p[1]),'as':name})
                if len(pts)>2:
                    ar=ET.SubElement(geo,'Array',{'as':'points'})
                    for x,y in pts[1:-1]: ET.SubElement(ar,'mxPoint',{'x':str(x),'y':str(y)})
    c.save(); ET.indent(book); ET.ElementTree(book).write(str(target.with_suffix('.drawio')),encoding='utf-8',xml_declaration=True)
