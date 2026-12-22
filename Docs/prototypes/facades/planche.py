# PROTOTYPE (#324): one sheet in Atelier, crops of the 1600x1000 shots at their own size: the Arduino Mega's face, the
# Programmer's sections, the three notices, the popup and the popup when buying is refused.
import os
from PIL import Image, ImageDraw, ImageFont

here = os.path.dirname(os.path.abspath(__file__))
font = ImageFont.truetype(os.path.join(here, '../../../src/RetroComputer.View/Prototype/Fonts/unscii-16.ttf'), 16)
LABEL, GAP = 24, 16

# (label, shot, (left, top, right, bottom))
CROPS = [
    ("Face de l'Arduino Mega", 'facades-atelier', (278, 44, 1230, 378)),
    ('Panneau de commande : Programmeur avec puce, Programmeur vide', 'facades-atelier', (440, 710, 970, 918)),
    ('Annonces : tech débloquée (cliquable), refus, annulation', 'notices-atelier', (278, 382, 1230, 612)),
    ('Fenêtre modale', 'popup-atelier', (484, 348, 1116, 668)),
    ('Fenêtre modale, achat refusé', 'popup-refuse-atelier', (484, 328, 1116, 692)),
]

crops = [(label, Image.open(f'{here}/{shot}.png').convert('RGB').crop(area)) for label, shot, area in CROPS]
width = max(image.width for _, image in crops)
height = sum(image.height + LABEL + GAP for _, image in crops) - GAP
sheet = Image.new('RGB', (width, height), '#000000')
draw = ImageDraw.Draw(sheet)
draw.fontmode = '1'
y = 0
for label, image in crops:
    draw.text((8, y + 4), label, font=font, fill='#FFFFFF')
    sheet.paste(image, (0, y + LABEL))
    y += LABEL + image.height + GAP
sheet.save(f'{here}/planche.png', optimize=True)
