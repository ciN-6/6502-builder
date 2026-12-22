# Programmer

A case beside the breadboard with a ZIF socket of 28 contacts: it holds a programmable chip apart from the
circuit, and reads and writes its bytes. It costs {core.programmer.price}.

It has no pins, and no chip of its own: it works on the chip you put in its socket.

## Using it

1. Take the chip, an [AT28C256](part:core.at28c256), out of the circuit and put it in the socket.
2. Read its 32,768 bytes, or write a new image of 32,768 bytes into it.
3. Take it out of the socket and seat it in the circuit again.

The chip keeps its bytes with the power off: they go with the chip, wherever you plug it. A new one is erased, every
byte `$FF`. Writing replaces all the bytes, and an image is exactly 32,768 bytes long: the vectors are its last six.
