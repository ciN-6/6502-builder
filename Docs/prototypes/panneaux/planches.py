# PROTOTYPE (#323): one sheet per Drawer and scene, variants 1, 2 and 3 at native pixel scale: from left to right for the left
# and right Drawers, from top to bottom for the bottom one. Scene A has no suffix, scene B ends in -b.
import os
from PIL import Image, ImageDraw, ImageFont

here = os.path.dirname(os.path.abspath(__file__))
font = ImageFont.truetype(os.path.join(here, '../../../src/RetroComputer.View/Prototype/Fonts/unscii-16.ttf'), 16)
NAMES = ['1  Traits', '2  Cadres', '3  Listing']
LABEL, GAP = 24, 16

# (left, top, right, bottom) of each Drawer in a 1600x1000 shot.
AREAS = {
    'a': {'gauche': (0, 44, 312, 1000), 'droite': (1132, 44, 1600, 1000), 'bas': (320, 598, 1132, 1000)},
    'b': {'gauche': (0, 44, 312, 1000), 'droite': (1132, 44, 1600, 1000), 'bas': (320, 638, 1132, 1000)},
}

for scene, areas in AREAS.items():
    images = [Image.open(f'{here}/{i}-{scene}-atelier.png').convert('RGB') for i in (1, 2, 3)]
    for drawer, area in areas.items():
        width, height = area[2] - area[0], area[3] - area[1]
        stacked = drawer == 'bas'
        size = (width, 3 * (height + LABEL) + 2 * GAP) if stacked else (3 * width + 2 * GAP, height + LABEL)
        sheet = Image.new('RGB', size, '#000000')
        draw = ImageDraw.Draw(sheet)
        draw.fontmode = '1'
        for index, image in enumerate(images):
            x, y = (0, index * (height + LABEL + GAP)) if stacked else (index * (width + GAP), 0)
            draw.text((x + 8, y + 4), NAMES[index], font=font, fill='#FFFFFF')
            sheet.paste(image.crop(area), (x, y + LABEL))
        sheet.save(f'{here}/planche-{drawer}{"-b" if scene == "b" else ""}.png', optimize=True)
