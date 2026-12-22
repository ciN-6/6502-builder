# PROTOTYPE (#321): stacks the areas with icons, at twice their size, one column per variant, one sheet per palette.
import os
from PIL import Image
here = os.path.dirname(os.path.abspath(__file__))
AREAS = [(190, 0, 600, 44), (1370, 0, 1600, 44), (515, 80, 925, 135), (570, 390, 865, 440), (40, 75, 325, 190), (40, 455, 325, 520),
         (1110, 70, 1550, 120), (1110, 200, 1550, 265), (1110, 450, 1550, 495), (340, 775, 700, 820), (790, 760, 1095, 880), (1045, 630, 1095, 755)]
for palette in ('atelier', 'c64', 'ambre'):
    images = [Image.open(f'{here}/{i}-{palette}.png').convert('RGB') for i in (1, 2, 3)]
    width = max(a[2] - a[0] for a in AREAS) * 2
    height = sum((a[3] - a[1]) * 2 + 12 for a in AREAS)
    sheet = Image.new('RGB', (width * 3 + 40, height), '#000000')
    for column, image in enumerate(images):
        y = 0
        for a in AREAS:
            crop = image.crop(a)
            sheet.paste(crop.resize((crop.width * 2, crop.height * 2), Image.NEAREST), (column * (width + 20), y))
            y += crop.height * 2 + 12
    sheet.save(f'{here}/planche-{palette}.png', optimize=True)
