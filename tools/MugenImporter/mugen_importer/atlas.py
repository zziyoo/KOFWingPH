"""Deterministic source-order shelf atlas packing."""
from .png import encode_png

DEFAULT_ATLAS_SIZE=2048

class Shelf:
    """One placement algorithm for source layout witnesses and the actual atlas writer."""
    def __init__(self,size):
        self.size=size;self.page=self.x=self.y=self.row=0

    def place(self,w,h):
        if min(w,h)<1 or max(w,h)>self.size:raise ValueError(f'image {w}x{h} exceeds atlas size {self.size}')
        if self.x+w>self.size:self.x,self.y,self.row=0,self.y+self.row,0
        if self.y+h>self.size:self.page+=1;self.x=self.y=self.row=0
        rect=dict(page=self.page,x=self.x,y=self.y,w=w,h=h)
        self.x+=w;self.row=max(self.row,h)
        return rect

class Atlas:
    def __init__(self,directory,size=DEFAULT_ATLAS_SIZE):
        self.directory,self.size=directory,size
        self.layout=Shelf(size);self.page=0
        self.pixels=bytearray(size*size*4);self.used=False

    def add(self,image):
        w,h,size=image.width,image.height,self.size
        rect=self.layout.place(w,h)
        if self.page!=rect['page']:
            self.flush();self.page=rect['page'];self.pixels=bytearray(size*size*4)
        x,y=rect['x'],rect['y']
        for row in range(h):
            dest = ((y + row) * size + x) * 4
            self.pixels[dest:dest+w*4] = image.rgba[row*w*4:(row+1)*w*4]
        self.used = True
        return rect

    def flush(self):
        if self.used:
            (self.directory / f'atlas-{self.page:03d}.png').write_bytes(
                encode_png(self.size, self.size, self.pixels))
            self.used = False
