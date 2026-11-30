"""Rebuild the local documentation pack. UML PNGs are rendered from .puml beforehand."""
import re
import tempfile
from pathlib import Path
from xml.sax.saxutils import escape

from pypdf import PdfReader, PdfWriter
from reportlab.lib import colors
from reportlab.lib.pagesizes import A4, landscape
from reportlab.lib.styles import ParagraphStyle
from reportlab.lib.utils import ImageReader
from reportlab.pdfgen.canvas import Canvas
from reportlab.platypus import CondPageBreak, Paragraph, SimpleDocTemplate, Spacer, Table, TableStyle

from scene import ROOT, fonts, export, INK, MUTED, GREEN, LINE, PALE, PAPER
from idef import models as idef
from wireframes import models as wireframes
from mobile_design import models as mobile_design

DOC=ROOT/'docs'; PW,PH=A4


def inline(text):
    text=re.sub(r'\[([^\]]+)\]\([^)]+\)',r'\1',text); text=escape(text)
    return re.sub(r'`([^`]+)`',r'<font color="#246553">\1</font>',re.sub(r'\*\*(.*?)\*\*',r'<b>\1</b>',text))


def footer(c, w, label, page):
    c.setStrokeColor(colors.HexColor(LINE)); c.line(38,39,w-38,39); c.setFillColor(colors.HexColor(MUTED)); c.setFont('Desk',8.2); c.drawString(38,24,label); c.drawRightString(w-38,24,str(page))


def section(path, out, number):
    text=path.read_text(encoding='utf-8').splitlines(); story=[]
    base=ParagraphStyle('base',fontName='Desk',fontSize=10,leading=14.7,spaceAfter=7,textColor=colors.HexColor(INK),splitLongWords=1)
    styles={'h1':ParagraphStyle('h1',parent=base,fontName='DeskBold',fontSize=23,leading=29,spaceAfter=16,keepWithNext=1),
            'h2':ParagraphStyle('h2',parent=base,fontName='DeskBold',fontSize=14,leading=18,spaceBefore=11,spaceAfter=6,keepWithNext=1),
            'list':ParagraphStyle('list',parent=base,leftIndent=13,firstLineIndent=-11),
            'cell':ParagraphStyle('cell',parent=base,fontSize=8.4,leading=11.7,spaceAfter=0),
            'head':ParagraphStyle('head',parent=base,fontName='DeskBold',fontSize=8.5,leading=11.7,spaceAfter=0)}
    i=0
    while i<len(text):
        line=text[i].strip(); i+=1
        if not line: continue
        if line.startswith('|'):
            rows=[line]
            while i<len(text) and text[i].startswith('|'): rows.append(text[i]); i+=1
            cells=[]
            for idx,row in enumerate(rows):
                if re.fullmatch(r'[| :\-]+',row): continue
                cells.append([Paragraph(inline(t.strip()),styles['head' if idx==0 else 'cell']) for t in row.strip('|').split('|')])
            width=PW-83
            proportions={'requirements':[.095,.23,.675],'criteria':[.26,.54,.2],'architecture':[.27,.73],'acceptance':[.085,.44,.475]}[path.stem]
            table=Table(cells,colWidths=[v*width for v in proportions],repeatRows=1,hAlign='LEFT')
            table.setStyle(TableStyle([('BACKGROUND',(0,0),(-1,0),colors.HexColor(PALE)),('ROWBACKGROUNDS',(0,1),(-1,-1),[colors.white,colors.HexColor(PAPER)]),('VALIGN',(0,0),(-1,-1),'TOP'),('LINEBELOW',(0,0),(-1,-1),.45,colors.HexColor(LINE)),('LEFTPADDING',(0,0),(-1,-1),6),('RIGHTPADDING',(0,0),(-1,-1),6),('TOPPADDING',(0,0),(-1,-1),5),('BOTTOMPADDING',(0,0),(-1,-1),5)])); story.extend([table,Spacer(1,7)]);continue
        if line.startswith('# '): key='h1'; line=line[2:]
        elif line.startswith('## '): key='h2';line=line[3:]
        elif line.startswith('- '): key='list';line='•  '+line[2:]
        else: key=None
        style=styles[key] if key else base
        if key=='h2' and next((v.strip() for v in text[i:] if v.strip()),'').startswith('|'):
            style=ParagraphStyle('tableHeading',parent=style,keepWithNext=0); story.append(CondPageBreak(85))
        story.append(Paragraph(inline(line),style))
    if story and isinstance(story[-1],Spacer): story.pop()
    def furniture(c,doc):
        c.setFont('DeskBold',8); c.setFillColor(colors.HexColor(GREEN)); c.drawString(41,PH-33,'РЕМБЮРО   /   DESKTOP'); c.drawRightString(PW-42,PH-33,'ПРОЕКТНАЯ ЗАПИСКА    /    '+number); footer(c,PW,path.name,doc.page)
    SimpleDocTemplate(str(out),pagesize=A4,rightMargin=36,leftMargin=36,topMargin=47,bottomMargin=46,title='РемБюро').build(story,onFirstPage=furniture,onLaterPages=furniture)


def figure(out, name, title, caption, land=False):
    w,h=landscape(A4) if land else A4; c=Canvas(str(out),pagesize=(w,h),invariant=True); c.setFillColor(colors.HexColor(GREEN));c.setFont('DeskBold',9);c.drawString(30,h-29,'РЕМБЮРО   /   МОДЕЛЬ СИСТЕМЫ');c.setFillColor(colors.HexColor(INK));c.setFont('DeskBold',18);c.drawString(30,h-58,title);c.setFont('Desk',9);c.drawString(30,h-77,caption)
    img=ImageReader(str(DOC/'diagrams'/(name+'.png'))); iw,ih=img.getSize(); k=min((w-60)/iw,(h-150)/ih); c.drawImage(img,(w-k*iw)/2,53+(h-150-k*ih)/2,k*iw,k*ih,mask='auto'); footer(c,w,'Исходник: docs/diagrams/'+name+'.puml','UML' if name!='er' else 'ER');c.showPage();c.save()


def cover(out, entries):
    c=Canvas(str(out),pagesize=A4,invariant=True)
    def txt(x,y,text,size=11,bold=False,color=INK):c.setFillColor(colors.HexColor(color));c.setFont('DeskBold' if bold else 'Desk',size);c.drawString(x,y,text)
    c.setFillColor(colors.HexColor(INK));c.rect(0,PH-351,PW,351,fill=1,stroke=0)
    txt(40,PH-53,'Р Е М Б Ю Р О     /     Р А Б О Ч Е Е   М Е С Т О',10,True,'#C3E9AA');txt(40,PH-142,'Ремонт бытовой',35,True,'#FFFFFF');txt(40,PH-189,'техники',35,True,'#FFFFFF');txt(41,PH-236,'Настольная программа диспетчера',17,False,'#D5E9D9');txt(41,PH-299,'DESKTOP  1.0      /      WINDOWS      /      ВАРИАНТ  04',10,True,'#C3E9AA')
    txt(40,PH-396,'Паспорт выпуска',21,True)
    for i,(label,value) in enumerate([('Основание','Учебная практика · 09.02.07'),('Предмет','Диагностика, гарантийные случаи, склад запчастей'),('Решение','RemBuro.sln · C# / WPF · .NET Framework 4.8'),('Запуск','release/RemBuro.exe · локальные демонстрационные данные'),('Граница','Без сервера, SQL и мобильного приложения')]):
        y=PH-448-i*49;txt(40,y,label,10,True,GREEN);txt(144,y,value,10);c.setStrokeColor(colors.HexColor(LINE));c.line(40,y-15,PW-40,y-15)
    txt(40,101,'КОМПЛЕКТ ДЛЯ ПРОВЕРКИ И ДЕМОНСТРАЦИИ',10,True,GREEN);txt(40,75,'Требования   /   архитектура   /   приёмка   /   диаграммы   /   макеты',10);footer(c,PW,'Настольная редакция · РемБюро','01');c.showPage()
    txt(40,PH-47,'НАВИГАЦИЯ   /   DESKTOP',9,True,GREEN);txt(40,PH-93,'Состав комплекта',24,True)
    start=3
    for i,(name,path) in enumerate(entries):
        y=PH-141-i*32;txt(40,y,name,12);c.setFont('DeskBold',11);c.drawRightString(PW-44,y,str(start));c.setStrokeColor(colors.HexColor(LINE));c.line(40,y-8,PW-40,y-8);start+=len(PdfReader(path).pages)
    txt(40,PH-473,'Запуск за пять шагов',17,True)
    steps=['1. Windows 10/11, .NET Framework 4.8/4.8.1. Возьмите отдельный RemBuro.exe.', '2. Запустите файл из пользовательской папки. Администратор не нужен.', '3. Демо-вход: desk@remburo.test    /    Praktika-42!', '4. Откройте реестр → RB-41014 → «Принять заявку». Все данные вымышлены.', '5. Пройдите сценарий приёмки; сохраните отчёт в CSV/PDF.']
    for i,line in enumerate(steps): txt(40,PH-509-24*i,line,10)
    txt(40,PH-680,'Хранилище: %LOCALAPPDATA%\\RemBuro\\workshop.xml',10,True,GREEN);txt(40,PH-707,'Сборка и восстановление описаны в README.md в корне решения.',10);footer(c,PW,'В PDF доступны закладки по разделам','02');c.showPage();c.save()


def main():
    fonts(); export(idef(),DOC/'diagrams'/'IDEF0'); export(wireframes(),DOC/'mockups'/'Desktop'); export(mobile_design(),DOC/'mockups'/'Mobile-design')
    with tempfile.TemporaryDirectory() as temp:
        t=Path(temp); entries=[]
        for i,(key,title) in enumerate([('requirements','Требования к настольной версии'),('architecture','Архитектура и модель данных'),('criteria','Карта критериев задания'),('acceptance','Сценарий защиты и приёмка')],1):
            target=t/(key+'.pdf');section(DOC/(key+'.md'),target,str(i).zfill(2));entries.append((title,target))
        for key,title,hint,land in [('use-case','UML · варианты использования','Диспетчер и служба печати Windows. 18 вариантов, обязательные и условные действия.',False),('activity','UML · от приёмки до выдачи','Дорожки показывают ответственность. Результаты мастера записывает диспетчер.',False)]:
            target=t/(key+'.pdf');figure(target,key,title,hint,land);entries.append((title,target))
        entries.append(('IDEF0 · контекст и декомпозиция',DOC/'diagrams'/'IDEF0.pdf'))
        figure(t/'er.pdf','er','ER · целевая реляционная модель','18 таблиц. PK — первичный ключ, FK — внешний, UQ — уникальный. Это проект БД, не зависимость EXE.',True);entries.append(('ER · целевая реляционная модель',t/'er.pdf'));entries.append(('Макеты · 12 экранов Desktop',DOC/'mockups'/'Desktop.pdf'))
        entries.append(('Приложение § 8 · 5 эскизов Mobile (проект)',DOC/'mockups'/'Mobile-design.pdf'))
        cover(t/'cover.pdf',entries); w=PdfWriter();w.append(t/'cover.pdf',outline_item='Паспорт и оглавление')
        for name,path in entries:w.append(path,outline_item=name)
        w.add_metadata({'/Title':'РемБюро · Настольное рабочее место диспетчера','/Subject':'Ремонт бытовой техники · требования, архитектура, диаграммы и макеты'});w.write(DOC/'RemBuro-Desktop.pdf');w.close()

if __name__=='__main__': main()
