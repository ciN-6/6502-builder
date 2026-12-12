Chapter 1: Writing machine code by hand
0:000 secondsI'm in the process of building a basic computer using a version of the 6502 microprocessor and so far I've just programmed it to blink some LEDs like
0:077 secondsthis and the program I wrote that's doing this is stored on this ROM chip oh really it's a programmable ROM chip so we can actually change the program but if we pull the chip out we can put it in
0:1515 secondsa programmer and take a look at what's on it so this is an 80 28 C 256 chip so we just go to read here and read the
0:2424 secondsdevice here's the program that was running it's just a bunch of hexadecimal numbers but of course they have meaning so a nine means to load the next byte
0:3333 secondsinto the a register so this is going to load FF into the a register eight D means to store the contents of the a register into the address in the next
0:4242 secondstwo bytes here and so on until we get to this four C zero five eight zero which obviously means to loop back and keep repeating this well if that doesn't seem
0:5050 secondsso obvious to you then you're not gonna be surprised to hear that no one actually writes software this way even for your really low level stuff like this now my last video I actually did
0:5959 secondswrite this program by writing out the machine code here by hand you know with a little bit of Python code down here to sort of massage it into a binary file of
1:061 minute, 6 secondsthe of the appropriate size but of course you know it just isn't practical to write machine code by hand like this for you know anything more complex instead the way to do this is to write
Chapter 2: Introduction to assembly
1:151 minute, 15 secondsour program using assembly language so we can actually just say load a FF and store a six zero zero two or you know
1:231 minute, 23 secondswhatever else we want and then we can use an assembler which is just a program that will convert this to machine code without us having to worry about what all the different up codes are so of
1:321 minute, 32 secondscourse we're gonna need an assembler and there are a number of different assemblers out there for the 6502 so I'm gonna use this thing called vasan it's you know looks like it's actively
1:391 minute, 39 secondsmaintained it's written by Volcker bar Thurmond and a lot of work on the 6502 stuff was done by Frank Willow but you can see you know it supports the 6502
1:471 minute, 47 secondsfamily it supports a number of different syntax flavors I'm going to be using the hold 8-bit style syntax and it'll give us this raw binary output which is what
1:551 minute, 55 secondswe need in order to write to our problem but in any event you can download the source code from the website here and compile it yourself I've got it
2:042 minutes, 4 secondsdownloaded here we just do make actually we have to do PU equals 6502 and syntax
2:112 minutes, 11 secondsis old-style and we get a few warnings but that should generate this file here which is
2:192 minutes, 19 secondsthe actual assembler and so if we run that you can see okay wants an input file and so you can either compile this yourself or if you go back to the
2:262 minutes, 26 secondswebsite go to Volkers page here he's got binaries here for Mac Windows and Linux for the 6502 so you can just download
2:352 minutes, 35 secondsthat and that ought to be what you need so once we have the assembler now let's run it to translate this assembly language program just this this two line
Chapter 3: Compiling with vasm
2:422 minutes, 42 secondsthing I've written here into a raw binary file that we can put on the ROM so they save this so now if we run the
2:492 minutes, 49 secondsassembler with that file there it goes and so what did it do well by default it puts its output into a file called a dot
2:562 minutes, 56 secondsout so we take a look at that we can see it's actually a text file that has a bunch of stuff in it and it does have the opcodes here spelled out in in
3:043 minutes, 4 secondshexadecimal but this is just a text file yeah we can't put this on the EEPROM directly like this you know we need a we need a binary file but if we go take a
3:123 minutes, 12 secondslook at the documentation for the assembler you can see there's a bunch of options and one of those options is - F format to use a particular output format
3:203 minutes, 20 secondsand it says C the chapter on output drivers for more details but if we take a look at the let's see there's an output module here for simple binary
3:273 minutes, 27 secondslet's take a look at that and here it says the simple binary output module can be selected with the - f bin option so let's do that so I'll run the assembler
3:363 minutes, 36 secondsagain with the - f bin and a file name and now if we look at a dot out well now it just looks like a couple unknown
3:443 minutes, 44 secondscharacters I guess this is this is the contents of the file which is sort of what we expect right it's just a binary file with a couple instructions in it so let's do a hex dump to see exactly
Chapter 4: Understanding opcodes
3:523 minutes, 52 secondswhat's in there and here we go we've got our program - a nine is the opcode for load a FF and then eight D is the opcode
3:593 minutes, 59 secondsfor store a and then it's got the six zero zero two here and so that matches the program that we wrote now a couple things I'll point out here in the
4:074 minutes, 7 secondsprogram before I get too far is you see there's a hash symbol here and then the dollar signs and these have meaning to the assembler so the dollar sign here
4:154 minutes, 15 secondsfor example means that the number is hexadecimal so if I left off this dollar sign and this would be address six thousand two decimal not address six
4:224 minutes, 22 secondszero zero two hexadecimal which is what want and in that the hash sign up here means that this load a is a load immediate meaning it's loading the value
4:304 minutes, 30 secondsFF into the a register and if I left off this hash symbol then this would actually mean to load whatever data is
4:374 minutes, 37 secondsat address FF or or really address a 0 0 FF load load whatever is at that memory address into a register sorry I actually
4:464 minutes, 46 secondslet me leave the the hash symbol off and save this and show you what that does so I go back and and just rerun the assembler and take a look at the hex
4:544 minutes, 54 secondsdump you can see instead of having you know this instruction being a 9 FF it's now instruction a 5 FF so it's actually
5:025 minutes, 2 secondsa different opcode even though the only thing we changed was was just leading leaving off this hash symbol that was here you know so getting rid of that
5:095 minutes, 9 secondshash symbol actually changes the opcode so we look at the data sheet for the microprocessor we can see a 5 is still an opcode for the load a instruction
5:175 minutes, 17 secondsjust like a 9 but where a 9 is is sort of under this you know go figure it's a hash column here that means an immediate
5:245 minutes, 24 secondsdata a 5 is ZP which is 0 page which you know means it's loading from an address that starts with 0 0 in this case would
5:325 minutes, 32 secondsbe 0 0 FF which is very different from what we want so it turns out that hash symbol is pretty important here but
Chapter 5: Creating a looping program
5:395 minutes, 39 secondsanyway now if we want to recreate the rest of that blink program that we started with we can just continue to do that in assembly language here so I could put out five five hex into the a
5:485 minutes, 48 secondsregister which is just the alternating ones and zeros and then store that out to address 6 0 0 0 which will put it on the LEDs and then load a a which is the
5:565 minutes, 56 secondsother alternating bits and then store that to put that on the LEDs and at the bottom I had a jump instruction here to create a loop so that's pretty much what
6:046 minutes, 4 secondswe had before but instead of us having to look up and type in the actual hex op codes we're using these mnemonics so it's you know much easier to read and write now one thing I'll point out that
6:136 minutes, 13 secondsthat maybe isn't that obvious is that each line here has some spaces at the beginning it turns out to be really important that each instruction has some spaces or a tab or something in front of
6:216 minutes, 21 secondsit like this otherwise the assembler will give you all sorts of errors and I'll get into why that is in a minute but you definitely wanna make sure you've got some blank space the beginning of each line so let's save
6:296 minutes, 29 secondsthis and go ahead and assemble it and now if we hex dump the output here's what we get and it's more or less identical to what we have in the run
6:386 minutes, 38 secondsin fact if we take a look at that you can see these first 18 bytes here the firt you know the the actual program itself is identical to what was in the
6:476 minutes, 47 secondsROM but of course the ROM image is more than 18 bytes in fact it's 32,768 bytes and it has to be exactly that size because that's how big the the EEPROM
6:566 minutes, 56 secondsthat we're using is also at the end here at fffc well well it's 7f FC + f7 FF d in the ROM which is going to appear at
7:037 minutes, 3 secondsaddress F of FC and F of FD in memory this is the the reset vector and this you know this 0 0 8 0 is what tells the
7:117 minutes, 11 secondsprocessor where to start executing code you know at address eight zero zero zero so our assembler is giving us this but we you know we need all this padding
7:197 minutes, 19 secondshere to get the file to be exactly 32 K long and we need this zero zero eight zero here so how can we do that well this is something the assembler actually
Chapter 6: Using origin and word
7:277 minutes, 27 secondsmakes really easy for us if we go back to our code we can use the origin direction which is org and this origin directive tells the assembler where the
7:357 minutes, 35 secondsthe following code goes in memory so at the very top here I can say you know org eight zero zero zero and and this says
7:437 minutes, 43 secondsthe next statement you know this load a here is going to be a tad rs.8000 and the reason we want to say that the first instruction is at address eight zero zero zero is because even though it's
7:517 minutes, 51 secondsthe first instruction in the in the first byte of the ROM here remember the ROM is only enabled when the processor sets the top address line a 15 when it sets that high and so if a
8:008 minutes15 is a 1 but all the rest of these address lines are all zeros all these address lines here are all zeros then that's what's going to give us the first bite out of the ROM right the rom is
8:088 minutes, 8 secondsenabled and we're and we're getting the first bite out of it but from the processors perspective it's not reading address 0 it's reading address 8 0 0 0
8:168 minutes, 16 secondsso this org directive at the top just tells the assembler a you know the processor is gonna think that the code in this file starts at address eight zero zero which is fine but now we can
8:248 minutes, 24 secondsdo another org directive down here at the bottom for address fffc which says that the next thing after
8:318 minutes, 31 secondsthis goes at address fffc so right here after that org direct if we want to just tell the assembler just put the address eight zero zero zero
8:398 minutes, 39 secondsbecause that's the start address we want to have at this you know FFF C position and we can do that with the dot word directive which just puts a word which
8:478 minutes, 47 secondsis just a 16-bit value into the output so we could say word eight zero zero now if we save this and assemble
8:558 minutes, 55 secondsthis whoops assemble it you get some errors here so unknown mnemonics a.org
9:029 minutes, 2 secondsword it doesn't understand and that's because we actually need to tell the assembler we want to use these directives with dots in front of them so what we want to do is use the dash dot
9:119 minutes, 11 secondsder option here and okay there we go so now let's take a look at the output so if we do a hex dump of a dot out and
9:189 minutes, 18 secondsthere we go we've got the first the first 18 bytes are the same that's our program and then we have a whole bunch of zeros all the way up to ffff C and F
9:259 minutes, 25 secondsof F D which is now their zero zero eight zero so this is almost exactly what we want it's actually two bytes
9:329 minutes, 32 secondsshort because we need two more bytes here to get the file to be exactly 32768 bytes long but you know that's easy
9:399 minutes, 39 secondsenough we can just add another word to the end here it could be whatever and now let's assemble this and do a hex
9:499 minutes, 49 secondsdump and there we go so it's the right length right so 7f f f is the last byte here it's got the zero zero eight zero in the right place for the reset vector
9:589 minutes, 58 secondsand it's got our program here at the beginning so of course now we could just write this file to the EEPROM like like we have in them in previous videos and
10:0510 minutes, 5 secondsrun the program but there's still a few more things we can do to make things even easier for us if we go back to our code one thing that's really tricky
Chapter 7: Using assembly labels
10:1210 minutes, 12 secondsabout this is we have this jump eight zero zero five here and the goal of that is to create a loop out of this block here and so the eight zero zero five is
10:2110 minutes, 21 secondssupposed to be the address where this load a is but you know I only know that because I know well we're starting at eight eight zero zero zero and the load a is one byte and this this FF is one
10:3010 minutes, 30 secondsbyte and the store a this is three bytes and so then this must be a zero zero five but you know that that's a just a bug waiting to happen you know as soon
10:3810 minutes, 38 secondsas anything changes this the address of this instruction could change so instead we can actually have the assembler keep track of all that so I could put a label
10:4610 minutes, 46 secondshere call it loop and then instead of jumping to address eight zero zero five I can just jump to that label loop and now that's way better so it's much
10:5510 minutes, 55 secondseasier to tell what's going on here so we have you know a loop here and because we're not hard coding that address if this code moves around in the future then nothing's going to break and now
11:0411 minutes, 4 secondsyou may have noticed that unlike every other line in this while this label here is not indented and that's very much intentional because that's how the assembler knows that it's
11:1211 minutes, 12 secondsa label now if we want we can add another label at the top here for the initialization code and then down here at the bottom for our reset vector
11:1911 minutes, 19 secondsinstead of hard-coding that we can just use that reset label so let's save this and assemble it again
11:2811 minutes, 28 secondsand we take a look at the output you can see it's the same as before so that jumped that for C zero five eight zero
11:3511 minutes, 35 secondsis the same it's still using address eight zero zero five but now you know we didn't have to keep track of that and figure that out on our own and of course
11:4311 minutes, 43 secondsthe reset vector here is still zero zero eight zero so that so that's the same as well so hopefully you'll find this code here to be much more legible and maintainable than just a raw listing of
11:5111 minutes, 51 secondshex codes that we started with so for example we can actually change this program pretty pretty easily now so let's let's make some changes here after
Chapter 8: Rotating LED display
11:5811 minutes, 58 secondswe initialize the interface adapter here let's let's output something right away so I'll do five zero hex and output that
12:0712 minutes, 7 secondsand then in the loop what I'll do is a rotate write instruction and then this instruction just by itself will shift all of the bits in the a register to the
12:1512 minutes, 15 secondsright you're rotating the rightmost bit back around to the left and then once we do that what I can do is we'll just store the modified a register back to
12:2312 minutes, 23 secondsaddress six zero zero zero two to put it out on the LEDs and I'll get rid of the rest of this and that'll actually just be our loop there so this whole program
12:3112 minutes, 31 secondsis you know we're initializing the interface adapter here where we're outputting the five zero hex pattern to the LEDs and then in our loop we're just
12:3912 minutes, 39 secondsyou know essentially just shifting that pattern to the right and rotating it around so we should see something kind of interesting on the LEDs with that let's save this and I'll run the
12:4712 minutes, 47 secondsassembler again and then do a hex dump of the output there and if we look what we've got here I've got a nine which is
12:5412 minutes, 54 secondsload a FF and then we have our eight D which is store a zero two six zero which is actually I know another nice thing about the assembler is you know it's
13:0313 minutes, 3 secondsfiguring out how to put this in the little endian format this sort of backwards format because this is address six zero zero two and of course in our
13:1113 minutes, 11 secondscode you know we just type six zero zero two we don't have to think about the fact that it has to be stored in this sort of backwards format in the hex file anyway then we've got load a-50
13:1913 minutes, 19 secondsstore a6000 then this 6a opcode that's got to be the opcode for rotate right and then another store a6000 and then
13:2913 minutes, 29 secondsour jump so for CEA's jump but this time we're jumping to well this is going to be eight zero zero a but of course we didn't have to worry about figuring that
13:3713 minutes, 37 secondsout the assembler just knew you know that's the right place to jump to get back to the loop label which which I guess would be sort of here-ish so let's
13:4513 minutes, 45 secondssee what this program does let's write it to the EEPROM there we go now I'll
Chapter 9: Final test and conclusion
13:5713 minutes, 57 secondsput the EEPROM back in our circuit here and power it up I'll reset ok there's
14:0314 minutes, 3 secondsfive and you know there it goes so it's got those two bits from the the five
14:1014 minutes, 10 secondszero and it's rotating them right which it looks like it's going left because I've got the the bit sort of swapped around here on you know physically but
14:1914 minutes, 19 secondsit's rotating it right and you'll see this bit now goes into the carry bit and then the carry bit comes back so there's actually sort of a hidden ninth bit in this rotation which is the carry bit but
14:2814 minutes, 28 secondsotherwise that's what our programs supposed to do and of course now being able to write programs in assembly language for this little computer we're building means that we'll be able to do
14:3514 minutes, 35 secondssomething more complex than just blinking some LEDs early still be easier for us to write programs that are a little bit more complex not to say that blinking LEDs can't be fun but in the
14:4414 minutes, 44 secondsnext video I'm gonna hook these control signals up to this LCD display and we'll be able to write a program a little bit more easily to control it and actually
14:5114 minutes, 51 secondsdisplay some some more interesting text and remember if you want to follow along with these videos and build and program your own little computer I've gathered
14:5914 minutes, 59 secondsall the parts together that you'll need them and you can buy them on my website as a kit it comes with everything you'll need to build the basic computer and
15:0615 minutes, 6 secondsI've also got a kit for the the clock that I'm using here as well so you can check out Eater net slash 6502 for more information on all of that and as always
15:1515 minutes, 15 secondsthanks to all my patrons since your support is also critical in making these videos possible