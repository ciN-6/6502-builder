# PROTOTYPE (#322): the sheets, from the images `--shots` renders.
from pathlib import Path
from PIL import Image
O=Path(__file__).parent
def sheet(ims,out,cols):
    w,h=ims[0].size; rows=-(-len(ims)//cols)
    S=Image.new('RGB',(cols*w+(cols-1)*12,rows*h+(rows-1)*12),'#888')
    for i,m in enumerate(ims): S.paste(m,((i%cols)*(w+12),(i//cols)*(h+12)))
    S.save(O/out,optimize=True)
op=lambda n:Image.open(O/(n+'.png')).convert('RGB')
P=('atelier','c64','ambre')
sheet([op(f'menu-{m}-{p}').resize((640,400),Image.LANCZOS) for m in(1,2,3) for p in P],'planche-menus.png',3)
sheet([op(f'petit-{m}') for m in(1,2,3)],'planche-petit.png',3)
box=(400,240,1200,780)
sheet([op('menu-2-atelier'+x).crop(box) for x in('','-balayage')],'planche-balayage.png',2)
sheet([op('carriere-'+p).crop((800,0,1600,44)) for p in P],'planche-barre-du-haut.png',1)

# Second round: variant 1 without its border, and its pages.
N=('1a','1b','carrieres','options')
sheet([op('tour2-petit-'+n) for n in N],'planche-tour2-petit.png',2)
sheet([op(f'tour2-{n}-{p}').resize((640,400),Image.LANCZOS) for p in P for n in N],'planche-tour2.png',4)
