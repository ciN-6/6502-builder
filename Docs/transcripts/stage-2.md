Chapter 1: The first noop program
0:000 secondsI set out to write the classic Hello World program, but not like this. Not building on a whole stack of software, but starting with just a microprocessor.
0:066 secondsAnd this is the 6502 microprocessor that started the home computer revolution in the 1980s. But I haven't gotten too far just yet. You in the last video, we
0:1414 secondshooked this up and it is actually executing code. Um, but it's just not doing all anything all that interesting just yet. You I've got the datab bus pin hooked up here through these resistors.
0:2222 secondsuh so that no matter what the processor does it always reads 1 1 1 0 1 0 1 1 0 which is EA in hexodimal. So whenever it
0:3131 secondstries to fetch an instruction it always gets EA and that happens to be the op code for the noop or no operation instruction which does nothing. So we
0:4040 secondssaw in the last video the microprocessor initializes and fetches and executes instructions but right now we aren't able to feed it any instructions from
0:4747 secondsanything other than literally hardwiring this noop instruction. So, it just sits here successfully doing nothing forever.
0:5353 secondsSo, I guess it's running a program, but not a very interesting one. But, let's hook up a ROM chip that we can program with some different instructions that the processor will be able to fetch and
1:001 minuteexecute using different addresses. So, this is a 28C 256 EPROM. And the the 256 refers to the fact that can it can store 256K or 256,000 bits. And that's bits.
Chapter 2: Connecting the ROM chip
1:131 minute, 13 secondsSo, if you want to think in terms of bytes, it's going to be 32 kilobytes.
1:161 minute, 16 secondsNow, if we look at the pin out for the EPROM, you know, it's pretty straightforward.
1:201 minute, 20 secondsthere a bunch of address lines uh and then there's the this the eight data lines the IO lines and basically the way this works is if we set all these address lines to particular address then
1:291 minute, 29 secondswe get out some data on the data lines based on whatever we've programmed in the EPROM for that address so we can use this programmer to to program it ahead
1:361 minute, 36 secondsof time with whatever instructions or data we want the microprocessor to read but I'll get into that in a minute you know first let's walk through exactly how this is going to work now roughly
1:451 minute, 45 secondsspeaking it's pretty straightforward you know we'll hook up 15 address lines from the microprocessor over to the EPROM here. And then we'll hook up the eight data lines between the processor and the
1:531 minute, 53 secondsEPROM. And then whenever the processor wants to fetch an instruction from the EPRO, it'll set those 15 address lines to some particular address and use the data lines to read whatever data the
2:022 minutes, 2 secondsEPROM spits out at it. One thing you might notice is that EPROM's got 15 address lines, right? A Z through A14.
2:092 minutes, 9 secondsBut the microprocessor's got 16 address lines, A Z through A15. So what does that mean? Well, with 16 address lines on the microprocessor, the address can
2:172 minutes, 17 secondsbe anything from all zeros, which is, you know, an address of zero through all ones, which is an address of, you know,
2:242 minutes, 24 seconds65,000 or FFF in hex. So, basically, the microprocessor can access, you know, up to 65,000 unique uh addresses, but the
2:332 minutes, 33 secondsROM only needs 15 address lines because it can only hold 32K of data.
2:382 minutes, 38 secondsSo, we kind of have a choice here. If we just hook A0 through A14 directly from the microprocessor to the ROM just like we have here, then when the
2:462 minutes, 46 secondsmicroprocessor reads address 0 through 7 FFF or, you know, 32,767, then it's going to read address 0
2:542 minutes, 54 secondsthrough 7 FF or 32,767 from the EPROM, you know, which means it's going to be able to read from anywhere in the ROM, which is which is great. But then if the
3:023 minutes, 2 secondsprocessor tries to read from address 8000 through FFF, this this A15 line will be high. this this first bit here that's going to be high, but the rest of
3:113 minutes, 11 secondsthis the rest of the address lines are still going to count essentially from zero through 7 fff. So essentially the the processor is going to see the contents of the ROM sort of repeated twice.
3:213 minutes, 21 secondsAnd you know, maybe that's okay, but it's kind of a waste because we could use these addresses here for something else. So what we could do is we could
3:283 minutes, 28 secondsconnect that that A15 line that we otherwise weren't using. We could connect that up to the chip enable signal on the EPROM. And that's a that's
3:373 minutes, 37 secondsan active low signal. So what this will do is it'll say well the EPROM's only going to output anything. So the chip is enabled. The it's only going to output anything when when A15 is low because
3:463 minutes, 46 secondsthat's an active low signal. That way the the ROM sort of maps to the first half of the address space. But if the the processor tries to read from the
3:533 minutes, 53 secondsother half of the address space, then uh you know that top bit that A15 bit is going to be high. And so the ROM's not going to output anything. And that means we could have other things at these
4:024 minutes, 2 secondsaddresses like RAM or or input and output devices and so on. But you might remember from the last video that uh when the microprocessor starts up, the
4:094 minutes, 9 secondsfirst thing it does is it reads from address FFC and FFFD. It does that to figure out where to start fetching instructions. So we'd really like the
4:184 minutes, 18 secondsFFC and FFD addresses to be somewhere in our ROM so that we can, you know, program that start address in the ROM.
4:264 minutes, 26 secondsBut, you know, that's easy enough. We can just invert A15 before we uh before we connect it to the chip enable signal.
4:324 minutes, 32 secondsSo this way when the microprocessor is is reading from this upper half of the address space that A15 line is going to be high that first bit is a one. So this
4:404 minutes, 40 secondswill be high which when we invert it it'll be low. And then the the low signal here will will activate the chip enable which is an active low uh pin.
4:494 minutes, 49 secondsAnd so this inverter will essentially move the EPROM from the the lower half of the address space to the upper half of the address space, which means we can
4:564 minutes, 56 secondsget that FFC and FFD value out of the EPROM. Um, and then the lower part of the address space from zero all the way to 7 FFF. That'll be unused and we can
5:045 minutes, 4 secondsuse that in the future for something else. So let's hook this up. And actually, instead of an inverter, I'm going to use a NAND gate configured like this. And this is just the same as an
Chapter 3: Wiring the data bus
5:135 minutes, 13 secondsinverter because both pins are tied together like this. So if both inputs are high, then the output's going to be low. And if both inputs are low, then the output's going to be high. And I
5:215 minutes, 21 secondscould just as easily use an inverter, but you you'll see later why I'm using the nan gate. So I'll add the EPROM
5:295 minutes, 29 secondsand start by connecting power and ground. Then there are a couple control signals I can hook up. So we've got the right enable signal here, which is
5:365 minutes, 36 secondsactive low on pin 27. So I'll tie that high since that's just used for programming the EPROM. Yes. So even though it's a programmable ROM, it's
5:445 minutes, 44 secondsit's designed to function as a ROM, you know, read only memory. So once it's programmed and put into a circuit like this, we really only want to read from
5:505 minutes, 50 secondsit. Next, we'll tie pin 22, which is output enable. I'll tie that low so the output's always enabled. But of course, that's still only if the chip is
5:585 minutes, 58 secondsenabled. So really, by tying the output enable pin to ground like this, we're saying that the output of the EPROM will be enabled anytime the chip is enabled.
6:066 minutes, 6 secondsBut the chip enabled signal on pin 20, remember, we're going to hook that through the inverter back to A15, that the top address line. So let's do that.
6:156 minutes, 15 secondsNow remember for the inverter I'm actually going to use a nan gate. So I'll add a 74HC 00 which is which has four nan gates on it. And then I'll connect power and ground for this chip.
6:246 minutes, 24 secondsThen I'll connect the A15 line which is this pin right here. This is the address 15. I'll connect that around to pins 12
6:316 minutes, 31 secondsand 13 which are just two of the or the two inputs for one of the the nan gates on here. So I'll connect those two pins together which basically turns this into
6:396 minutes, 39 secondsan inverter. And then the output's on pin 11. So this is just the inverted copy. now of of A15. And I'll connect
6:476 minutes, 47 secondsthat around to the chip enabled signal over here on the EPROM. So now if the microprocessor is reading from the upper
6:546 minutes, 54 secondshalf of its address space, this A15 line will be high. And then we invert it over here. So now it'll be low. But then the chip enable signal here is active low.
7:027 minutes, 2 secondsSo the EROM will be active whenever the processor is reading from the upper half of the address space, which is what we want.
7:097 minutes, 9 secondsAnd now that's just this NAND gate here connecting from address 15 through to the chip enable line of the of the EPROM. Now the rest of this is pretty
7:177 minutes, 17 secondsstraightforward. We're just connecting uh address lines 0 through 14 and the data lines the eight data lines. So let's do that. I'll hook up the other 15
7:257 minutes, 25 secondsaddress lines from the processor to the EPROM. And again starting with A0 on the processor connecting to A Z on the EPROM and going all the way through A14 on the
7:347 minutes, 34 secondsprocessor connecting to A14 on the EPROM. And if you're doing this project yourself, you know, maybe you bought the kits from me with all the parts, definitely check out the data sheets to
7:427 minutes, 42 secondsmake sure you're connecting the right uh address lines to the right address lines. But once we've got the address lines hooked up, then we want to do the same thing with the data lines. But
7:507 minutes, 50 secondsfirst, let me get these resistors out of here since we're no longer hard coding that no instruction. So then I'll hook up the eight data lines from the microprocessor to the EPROM. And I'll
7:597 minutes, 59 secondsstart with D7 on the microprocessor and hook that to D7 on the EPROM and work my way back to D0 on the microprocessor, hooking to D0 on the EPROM. So now
8:088 minutes, 8 secondswhenever the processor wants to fetch an instruction from the EPROM, it can read from any address in the in the top half of the address space and it'll be able
8:158 minutes, 15 secondsto use these uh data lines, these blue wires to read whatever data the EPROM spits out at it. So now let's program the EPROM with some instructions. And
Chapter 4: Programming the ROM
8:248 minutes, 24 secondsmaybe a good place to start is to fill the EPROM with NOOP instructions. So, kind of where we started with the resistors hardwiring the noop instruction, but instead we'll just have
8:328 minutes, 32 secondsan EPROM full of NOOP instructions. And so, I'm going to use Python to create an EPROM image file, but you I suppose you could use anything that'll let you create a binary file with specific bytes
8:418 minutes, 41 secondsin it. Uh, I'm using Python because it's quicker and easier for me, but that has more to do with my personal familiarity with it than anything else. But anyway, I'm creating a bite array just full of
8:498 minutes, 49 secondshex EA bytes, and there's going to be 32,768 of them. And like the last video, I'm using the the EA hex because that's the
8:588 minutes, 58 secondsop code for a no op instruction. So when the processor reads that EA, it'll do nothing and just move on to the next bite. So nothing but EAs don't make for
9:069 minutes, 6 secondsa very interesting program, but at least it is a valid program. And then I can open a file to write it to. WB means write binary. And then out file will be
9:159 minutes, 15 secondsthe file handle. And then I can just use out file to uh write the ROM image. And
9:229 minutes, 22 secondsthat'll create a binary file called ROM.bin with exactly 32,768 hex EAS in it. And it has to be exactly
9:309 minutes, 30 seconds32,768 bytes long because that's how big the EPROM is. So 32K EPROM. So now if we save that and run it, that'll create a
9:399 minutes, 39 secondsROM.bin file. And if I dump the contents, you can see it's just full of EAS. And it goes from zero all the way
9:479 minutes, 47 secondsup. And the star just means the rest of the file is is the same as this line.
9:509 minutes, 50 secondsSo, it's just a whole bunch of EAS all the way up to 8,000 hex, which is 32,768.
9:579 minutes, 57 secondsAnd so, when we put this on the EPROM, uh, this is going to be address zero on the EPROM through uh, well, actually address 7 FFF. But when we put that on
10:0410 minutes, 4 secondsthe EPROM, remember that the processor is actually going to fetch those bytes from address 8000 through FFF, you know, because the EPROM is only active when
10:1210 minutes, 12 secondsA15, you know, that top address line is active. Okay, so let's get the EPROM programmed.
Chapter 5: Running the first program
10:1810 minutes, 18 secondsSo, I'll put the EPROM in the EPROM programmer here. And this is a TL8662 plus EPROM programmer, which seems to
10:2610 minutes, 26 secondswork pretty well. And it comes with Windows software, which will let you write a file to the EPROM. But there's also this open source miniro software that works with Mac or Linux. So, I can
10:3410 minutes, 34 secondsjust do mini pro, tell it what type of device I'm using. In this case, it's an AT28C 256 EPROM, and then tell it to write the ROM.bin file.
10:4510 minutes, 45 secondsAnd there it goes. It's programming the EPROM with the contents of that file full of EAS.
10:5210 minutes, 52 secondsAnd now let's try it out. I'll put the EPROM back in the circuit. And I'm going to hook up the Arduino Mega like I did in the last video. So I'm hooking up all
10:5910 minutes, 59 seconds16 address lines uh so we can monitor exactly what the processor is doing with them. So those are the 16 address lines and then I'll hook up all eight data
11:0611 minutes, 6 secondslines to the Arduino as well so we can see the data that the EPROM is outputting.
11:1111 minutes, 11 secondsThen I'll also hook up the readwrite signal so we can keep an eye on that and the clock signal so the Arduino knows when to sample everything. And speaking of the clock, let me hook up the clock
11:1911 minutes, 19 secondsmodule here. This will let us slow down, pause, and single step the clock. And then I'll connect the power. So make sure we connect the power here between
11:2711 minutes, 27 secondsthe clock and the rest of this. And connect a ground here, a common ground from the Arduino. Connect that somewhere. And then we can power it all up.
11:3711 minutes, 37 secondsNow, if I use the same Arduino program from the last video and open up the serial monitor, we can see the processor is reading EA bytes from somewhere and seems to be executing them. So, now hold
11:4611 minutes, 46 secondsdown reset and stop the clock and then we can single step through the initialization. So, first I'll clear the output here and I'll step through and then the first seven clocks are
11:5511 minutes, 55 secondsinitialization and then we should see it reads from address FF and FFD and remember from the last video
12:0212 minutes, 2 secondsit does that when it first resets to get the address to jump to to start executing. Now, since it reads EA and EA, then that means it's going to jump to address EA EA to start running code.
12:1212 minutes, 12 secondsSo, if we advance the clock again, we see it goes to address EA EA, and it reads uh an instruction. And of course, EA is the noop instruction. And so,
12:2012 minutes, 20 secondsit'll just keep fetching and running those EA no instructions, at least until it gets to the end of the EROM at address fff. But so far, this is basically what we're doing in the last
12:2712 minutes, 27 secondsvideo. It's just that instead of hardwiring all of those EAS as as just with those resistors, we're reading them from the EPROM. But let's make a change
Chapter 6: Changing the start address
12:3512 minutes, 35 secondsto the EPROM and see what happens. So the first thing I'll change is let's have it start executing at the beginning of the EPROM instead of address EA EA.
12:4312 minutes, 43 secondsAnd to do that, we'll have to change those addresses at FFC and FFD, which right now we're reading EA and EA, which is giving us the start address of EA. So
12:5312 minutes, 53 secondsto do that, you know, here after we fill up the ROM with EA bytes, what I can do is overwrite it with something else. So
12:5912 minutes, 59 secondsI can say the ROM at address 7 FFC should be zero and then ROM at address 7
13:0613 minutes, 6 secondsFFTD should be uh 80 hex. And this is where we have to be careful not to confuse ourselves. You know we're we're setting
13:1413 minutes, 14 secondsposition uh 7 FFC and 7 FFD of the ROM to these values. But because in order to enable the ROM the processor also has to set that A15 the top address bit to one.
13:2413 minutes, 24 secondsuh these values will actually appear to the processor at address FFC and FFFD and then the values here 00 and 800 the
13:3213 minutes, 32 secondsprocessor is going to interpret that as address 8000 and so that's where it's going to jump to start executing instructions but of course address 8000 to the processor is really address zero
13:4013 minutes, 40 secondsin the ROM and in this file that we're creating here so so actually with just this change let's give it a try so I'll save this and run the Python program to
13:4913 minutes, 49 secondsregenerate the file and now if we look at a hex dump of the ROM file You see it's still mostly full of EAS
13:5713 minutes, 57 secondsbut now we've changed these two bytes here at you know 7 FFC and 7 FFTD which of course will appear as FFC and FFFD to
14:0514 minutes, 5 secondsthe processor and then the processor is also going to read this address you know 0080. It's actually going to read that as address 8000 because the 6502
14:1214 minutes, 12 secondsprocessor always reads addresses with the the low order bite first followed by the high order bite. So it seems backwards but this is a relatively common way to store addresses. Um, and
14:2114 minutes, 21 secondsit's and it's the way the 6502 processor stores addresses. And it's uh you'll often see it referred to as little Indian, which just means that the the low order bite is is stored first.
14:3214 minutes, 32 secondsSo, let me fish the EPROM out of there and then we'll reprogram it. And so, I'll just run the programmer again to write the new file to the ROM. There it goes. And now, let's get the ROM back
14:4114 minutes, 41 secondsinto the circuit. And so, I'll reset everything by starting the clock up, holding down reset, and stopping the clock so we can walk through the initialization. So I'll clear the output
14:5014 minutes, 50 secondshere and then I'll step through the first seven clock cycles to initialize it. And then on the next clock cycle we can see when it reads from FFC it's
14:5914 minutes, 59 secondsgetting a 0 0 and then when it reads from FFD it's getting an 8 0. So now on the next step it should go to address 800 0.
15:0915 minutes, 9 secondsAnd there it goes. Goes to address 80000. And of course it's reading an EA there because that's what the rest of the EPROM is filled with. And of course if we just keep going it's just going to keep reading those EAs like before.
15:1815 minutes, 18 secondsCool. So now let's try writing a program that does something a little more interesting than just a bunch of noops.
Chapter 7: Writing a program to RAM
15:2315 minutes, 23 secondsYou know, because at this point the processor is going to try and execute any instructions that it finds, you know, starting at that address 8000, which is really address zero of the ROM.
15:3215 minutes, 32 secondsSo let's try feeding it some different instructions. Well, if we look at the data sheet for the microprocessor, it's got this table that shows us all the different op codes. And so for example,
15:4015 minutes, 40 secondsif we want to do a load a um flip over here, we can find this LDA instruction which is going to load some value into
15:4815 minutes, 48 secondsthe A register. And we can look here to see what the hexodimal uh op code is for for that load A instruction. And actually a number of different op codes
15:5615 minutes, 56 secondsfor load A depending on, you know, what we want to load into the A register. So for example, if we want to load the A register with a value for memory, the op
16:0316 minutes, 3 secondscode is AD in in hex and then we'd give it a memory address to load from. Or if we wanted to load from some memory address plus an offset, you know, from
16:1116 minutes, 11 secondsthe X or Y register, there are op codes for that and and other things. Or if we wanted to just load the A register with a particular immediate value, uh there's
16:1816 minutes, 18 secondsan op code for that. And that's what A9 is. So if we go back to where we're creating our ROM image file, if we set the first bite in our ROM to A9, you
16:2716 minutes, 27 secondsknow, this says load the next bite from ROM into the A register. So then we can set the next bite at location one here to you know some other random value you
16:3516 minutes, 35 secondsknow so you know let's just say 42 hex and then now these first two bytes here make up the first instruction that the processor is going to execute and it
16:4316 minutes, 43 secondssays load the value 42 into the A register and you know maybe that's not very exciting but now that we have a value in the A register we can do
16:5116 minutes, 51 secondssomething with it like you know try writing it to some other address so if we look back at our instruction op codes um go down here there's a store a
16:5916 minutes, 59 secondsinstruction down here at the bottom atom which will store the value in the A register to some location and again you know there's different addressing modes
17:0617 minutes, 6 secondsbut this first one 8D is going to store the value in the A register to an address so if we go back to our program you know after loading the A register
17:1317 minutes, 13 secondswith this you know value 42 if we add another instruction uh 8d that's going to stay store that value uh
17:2117 minutes, 21 secondsthat 42 somewhere uh in memory and it expects the next two bytes here to give it an address so we can set the next two
17:2717 minutes, 27 secondsbytes to you know say 0 0 and uh say 6 then you know these three bytes together the 8d0060
17:3517 minutes, 35 secondssay to store the contents of the a register at address 6000. So what is this actually going to do? Well let's give it a try. So I'll save this and
17:4417 minutes, 44 secondsthen I'll run the Python script to regenerate the ROM file. And now if we look at the hex dump for the ROM file we can see our program here in at the
17:5217 minutes, 52 secondsbeginning. So this is our program the load a42 and then the store a uh 6000 and then everything else is full of EA
17:5917 minutes, 59 secondsinstructions up here till the very end where we have the reset vector uh which tells it to start executing um you know right here at the start. Okay, so now
18:0718 minutes, 7 secondslet me just power this off and I'll fish the EPROM out of here so we can reprogram it. Get that back into the programmer and then I'll go ahead and reprogram it.
18:1618 minutes, 16 secondsSo writing that new ROM file. There it goes. Okay, and it's programmed. put the EPROM back in our circuit and I'll power
18:2318 minutes, 23 secondsit up. And then just to get this reset and everything, I'll let the clock run a little bit and then hold down reset to reset it while the clock is running and
18:3218 minutes, 32 secondsthen stop the clock. And then I'll uh go ahead and clear the output over here so we can see what's going on and then I'll start stepping the clock. So again, it's going to be seven clock cycles to
18:4018 minutes, 40 secondsinitialize and then the next two it's going to read the reset vector. And so we see it's reading 0 0 then 8 0. So,
18:4818 minutes, 48 secondsit's going to jump to 8,000. And there it goes. And now you can see it's reading A9 from address 8,000. And of
18:5518 minutes, 55 secondscourse, that's the op code for the load a instruction. And so, next we'll see that it reads uh the 42 hex. So, at this point, it should have loaded that 42 now
19:0319 minutes, 3 secondsinto the A register. And next, we're going to see the instruction 8D, which is the instruction to store the contents of the A register. So, then it'll it's
19:1219 minutes, 12 secondsgoing to keep going to get the address to store to. So we see a 0 0 and then 6 0. And so at this point it's read this instruction to say you know store a
19:2119 minutes, 21 secondsaddress you know 600 0 because right it's going to read that sort of backwards or in little Indian format if you will. But now watch the next clock
19:2919 minutes, 29 secondscycle. Now the processor set the address to 6,000 and now it's writing to that address instead of reading and it's
19:3619 minutes, 36 secondswriting the value 42. And then if we keep going, you can see it jumps back to address 805. And now it's just going to read, you know, the EA no instructions
19:4519 minutes, 45 secondssince that's what the rest of the ROM is filled with. But this is pretty interesting here. You know, we got the processor to actually write this value, which means, you know, it set all the
19:5219 minutes, 52 secondsaddress lines to 6,000 and then the processor put the value 42 on the data lines and and set the readwrite line low to to to indicate that it was writing.
20:0120 minutes, 1 secondSo in all these other cases, when we look at the data here, this data is coming from the EPROM, right? This is our program that we put in the EPROM.
20:0620 minutes, 6 secondsBut this 42 here, this is actually being put out on the bus by the processor itself. Now, in this case, there's nothing actually at address 6000. You know, the only thing connected to the
20:1420 minutes, 14 secondsprocessor other than, you know, the Arduino that we're just using for monitoring. You know, the only other thing connected is the EPROM, and it's only enabled for addresses 8,000 through
20:2320 minutes, 23 secondsFFF. So, in some sense, when the processor outputs to address 6,000 here, you know, it's just kind of yelling into the void. There's nothing actually
20:3020 minutes, 30 secondspaying attention to address 6000. But you know we could add some other hardware that responds to different addresses you know either RAM so you know data like the this 42 could you
20:3920 minutes, 39 secondsknow we could could be stored in memory somewhere or or other hardware you know in fact this is actually how we're going to do input and output you know so if we want to output data we just have some
20:4720 minutes, 47 secondshardware that responds when the processor uh sets the address lines to to a particular address like this and then from the processor's perspective
20:5420 minutes, 54 secondsit'll it'll just store different values to a particular address to tell the output hardware what to do. So let's think about what that output hardware might look like, you know. So if our
Chapter 8: Introduction to output
21:0321 minutes, 3 secondsprogram and and the processor, you know, is going to output data by writing to a particular address like this this you know, writing to address 6,000 for
21:1021 minutes, 10 secondsexample, then the output hardware, you know, whether you know it's it's a display or whatever it is, it needs to be able to look at the address lines of
21:1721 minutes, 17 secondsthe processor to see when they match, you know, this particular address. And then when they do, you know, grab the data from the data lines here and and do something with it. And you know the
21:2621 minutes, 26 secondsimportant insight here is that when the processor outputs data, you know, it's using the same address bus and the same data bus that it uses for everything else. You know, some processors might
21:3421 minutes, 34 secondshave separate interfaces or something to do IO. But the 6502 uses the same address bus and the same data bus that it uses to to fetch and execute
21:4221 minutes, 42 secondsinstructions or or access memory or or whatever else, you You know, so if we're thinking about how output hardware might work, then we've got to realize that,
21:4921 minutes, 49 secondsyou know, these address lines are going to be flipping all over the place and the data lines are flipping all over the place. And so the only thing that's relevant to the output hardware in all
21:5721 minutes, 57 secondsof this is this one moment here where the processor is actually using the address and data lines to output something. So, if we wanted some sort of output to display to display this 42 or
22:0622 minutes, 6 secondswhatever, um, then we'd need some hardware that's looking at the address lines and then only when they match 6,000, you know, grab the data, this 42
22:1422 minutes, 14 secondsand and latch it into an external register or something, you know, somehow store this 42, uh, because it's only there for this one clock cycle. So this
22:2222 minutes, 22 secondsmeans any kind of output device we need has to have at least two components. You know some address decode logic to detect when the processor is writing to this
22:2922 minutes, 29 seconds6000 address and then a latch to store the data that that's output so that it can be displayed even after the processor you know here has moved on to
22:3622 minutes, 36 secondsother things. Now when it comes to latching data I've got a whole series of videos where I build a CPU from scratch.
22:4122 minutes, 41 secondsAnd as part of that series, I've got videos where I talk about SR latches, Dlatches, D flip-flops, um, and then and how to build a register and even an
22:4922 minutes, 49 secondsoutput display all from scratch. So, if you want to go down that rabbit hole, well, you know, you're you're in luck.
22:5422 minutes, 54 secondsUh, but for this video, I'm going to use a chip that does a lot of that work for us. And that's the 65C22 versatile interface adapter. And as the
23:0323 minutes, 3 secondsname would imply, the 65C22 uh versal interface adapter is designed to work alongside the 65C02 microprocessor that we've already been
23:1123 minutes, 11 secondsusing. And it does a whole, you know, a whole bunch of interesting and useful things uh that would, you know, take multiple videos to fully explore. But one of the most basic things it does is
23:1923 minutes, 19 secondslatch data for input and output. So if we start by just looking at the pin out, you can get some sense of what it'll do for us. And it's got these D0 through D7
23:2823 minutes, 28 secondspins which interface right to our data bus. And it's also got the the F2 which is the the clock pin which is designed to connect right up to the same system clock that we use for the
23:3523 minutes, 35 secondsmicroprocessor. And you know the nice thing about this chip is because it's designed to work with the 6502 processor, you know, all the timing is going to just work, you know, so we just
23:4323 minutes, 43 secondshave to connect the same clock and it's just designed to be able to send data back and forth on on on the datab bus here. And you know, we could still go through all the timing diagrams and
23:5023 minutes, 50 secondsdouble check that it that it's actually going to work. But the point is the chips are designed to work together. So I'm not going to go through all that in this video. but it's got the clock, it's got the data, it's got a read write pin
23:5923 minutes, 59 secondsthat, you know, will connect right up to the readwrite pin on the processor. And then a couple of chip select pins, the CS1 and CS2 here that we can use to tell the chip when the processor is actually
24:0824 minutes, 8 secondstalking to it. And so we'll have to have some, you know, address decode logic that, you know, when we're writing to just the right address, it enables those those chip select pins. And so, you
24:1624 minutes, 16 secondsknow, basically once we hook this up, the processor is going to be able to easily talk back and forth to this chip.
Chapter 9: Adding the 6522 VIA chip
24:2024 minutes, 20 secondsAnd then on the other side, there's just a whole bunch of IO lines that that are latched. Yeah. So, we've got port A 0 through 7 and then port B 0 through 7.
24:2924 minutes, 29 secondsAnd these are these are latched outputs or or we can actually also use them for inputs. And so, one of the things that this chip lets us do is we can send some data from the processor over here. And
24:3824 minutes, 38 secondsthen it'll latch that data onto, you know, one of these IO ports over here, either port A or port B, and then hold that data there while the processor goes
24:4524 minutes, 45 secondson to do other things. And then it's got these four register select pins RS0 through RS3 uh that are used to select, you know, which port we're talking to
24:5224 minutes, 52 secondsor, you know, some of the other functions that the that the chip supports. So, we're going to hook up the clock, we're going to hook up the data bus, and we're going to hook up the readwrite signal. But before we get to
25:0025 minutesany of that, we need some logic to figure out when we're actually talking to this chip. So for example, if we want data that we're writing to, you know,
25:0725 minutes, 7 secondsaddress 6000 to be latched by the 6522, we need some logic to enable the 6522
25:1425 minutes, 14 secondswhen the processor is writing to or, you know, or reading from address 6,000. So for address 6,000 hex, this is what that looks like in binary. So this is what
25:2225 minutes, 22 secondsthe address lines will look like when the processor is writing to address 6,000. So, we need some logic that'll tell us if the address bits are set to
25:3025 minutes, 30 secondsthese values and then if they are, enable the chip select signals. And by enabling the chip select signals, that tells the 6522 that it's time to pay
25:3725 minutes, 37 secondsattention to the data bus. And the 6522 has actually two chip select signals, and they both have to be active. Uh, chip select one is active high and and
25:4425 minutes, 44 secondschip select 2 is active low, which is indicated with the bar over it. And actually, if you look at the data sheet, they don't have the bar. They just have chip select one and chip select 2B, but
25:5325 minutes, 53 secondsthe B at the end just means that chip select two bar. So, there should be a bar over it. But I guess instead of drawing the bar, they just put the B at the end. But anyway, that's what that
26:0226 minutes, 2 secondsmeans. So like RWB is read and then write with a bar over it like that. But in any event, I'll just draw it with the with the bar like that to indicate that
26:1026 minutes, 10 secondsit's an active low. So if we want to build some logic that will recognize when the address uh bits are set this way and then enable both of these chip
26:1726 minutes, 17 secondsselect signals um let's just actually just start with the first uh the first bits here. So if we just look at the first two bits um the first bit is a
26:2526 minutes, 25 secondszero and the second bits a one. So if we invert the zero and then just take the one and then and those together well that'll tell us that the first two bits
26:3326 minutes, 33 secondsare set correctly. And of course, we could actually build something similar with with only NAND gates that would look like this where here this this top NAND gate is essentially inverting that
26:4226 minutes, 42 secondszero. So just like the inverter we just saw and then we're ending it with with the one and then we get a zero over here. And actually we can feed that
26:4926 minutes, 49 secondsdirectly into the active low chip select two. So chip select two here will will be active when the first two bits of our address are right. Then what we can do
26:5826 minutes, 58 secondsis we can we can feed this third bit address 13 in uh directly into the chip select one because that's supposed to be a one when when our address is at 6,000.
27:0727 minutes, 7 secondsAnd so that'll be active and and check if the third bit of our address is a one. And so just like this, this will activate the 6522 when the first three
27:1527 minutes, 15 secondsbits are correct for an address of 6,000. But you might be wondering, you know, what about the rest of the bits? How do we check if they're all zeros?
27:2227 minutes, 22 secondsBecause because the rest of these bits are all supposed to be zeros if if the uh processor is writing to address 6,000. Oops. Well, you know, it might seem strange, but I'm actually not going
27:3027 minutes, 30 secondsto check those other bits at all. I'm just going to ignore them. So, that means that that this chip is actually going to be enabled for any address from
27:3827 minutes, 38 seconds6,000 all the way through 7 FF because those are the addresses from 6,000 through 7 FFF. Those are the addresses where those first three bits are 011.
27:4827 minutes, 48 secondsAnd I know what you're thinking. You know, that seems horribly inefficient, right? Are we really taking up, you know, over 8,000 addresses just for this one chip? you know, it seems like such a
27:5627 minutes, 56 secondswaste, right? But, you know, with engineering, everything is a trade-off. So, there's never like a perfect design.
28:0228 minutes, 2 secondsUh, because, you know, one factor that's always in play is cost. And, you know, a big advantage of this design is that it just uses these two nan gates. And in
28:1028 minutes, 10 secondsfact, you might have already spotted that that this nan gate here is already in our circuit because we're using it for the chip enable for the EPROM. So, we can we can actually kind of uh use
28:1828 minutes, 18 secondsdouble duty on that. So, really, you know, this design is only adding a single nan gate. So, yes, we're kind of wasting, you know, 8,000 addresses or whatever it is to activate this one
28:2728 minutes, 27 secondschip, but we're actually saving, you know, a whole bunch of logic gates because if we had to put logic gates in here to check that all of these bits were zeros, um, and and feed that into
28:3628 minutes, 36 secondssome logic that activated the the 6522, that would require a whole bunch of logic gates. And so, you know, it's a trade-off that ultimately depends on exactly what we're building this for.
28:4528 minutes, 45 secondsyou know, if we're trying to build something that requires, you know, a certain number of addresses where we need, you know, a certain amount of memory or certain amount of IO or something like that, you know, we might
28:5228 minutes, 52 secondshave to add that complexity to use our address space most efficiently. But if we don't actually need all of that address space, then maybe it makes more
29:0029 minutessense to accept something that, you know, kind of at first sight might seem like we're wasting some resource- like addresses. But really, we're saving on the resource that really matters in our
29:0829 minutes, 8 secondscase, which would be logic gates, you know, and and that's hardware, which, you know, if you're designing a product, that directly translates to cost. And, you know, I suppose yes, we're building
29:1629 minutes, 16 secondsthis as a hobby or something, so you might not care about that, which, you know, fair enough. But if you're interested in real world engineering, you're not always going to have the luxury of prioritizing your your
29:2429 minutes, 24 secondspersonal aesthetic of some ideal, you know, quote unquote design, you know, you're eventually going to have to make trade-offs like this. And one interesting, uh, factor of this design
29:3129 minutes, 31 secondsis if you wanted to add multiple 6522s, um, which, you know, if you want to expand this, you might want to do, um, you could just use address 12, 11, 10,
29:4029 minutes, 40 secondsand so on, and hook those up to the chip select, uh, one pin of the of the of the second or third or fourth 6522. So if
29:4729 minutes, 47 secondsyou want to add more uh more IO, uh this design makes it kind of easy to expand.
29:5129 minutes, 51 secondsStill not efficient use of the address space, but very efficient use of the hardware because you don't actually need to add any additional address decode logic. But anyway, uh let's uh start
Chapter 10: Wiring the output hardware
30:0030 minuteshooking this up. I'll start by disconnecting the Arduino so you can uh see what's going on in here. And I'll add the 65C22 chip here. And if we look back at the
30:0830 minutes, 8 secondspin out here, you can see the power and ground are VDD and VSSs. So pins 20 and and one. So I'll start by connecting
30:1530 minutes, 15 secondsthose. So pin 20 is power 5 volts and then pin one is ground. If we start with that address decode logic, you can see
30:2330 minutes, 23 secondsthat we've got the chip select one and chip select two that we're going to hook up to this logic here. And of course, we already have this nan gate hooked up here. So we've got address 15 coming
30:3230 minutes, 32 secondsdown. That's this green wire going into the two inputs of of one of these nan gates. And then the yellow wire is the output here that right now is going to
30:4030 minutes, 40 secondschip select for the ROM. But we can also take that and bring it into another input for another nan gate because this chip here has four nan gates on it. And
30:4730 minutes, 47 secondsthat's actually why I used a nan gate instead of an inverter here since we can use one chip that has four nan gates on it to do to do both things. So I'll
30:5530 minutes, 55 secondsconnect the output of this nan gate around to the input of another or one of the inputs of another nan gate on the same chip.
31:0231 minutes, 2 secondsSo that's this connection here. And then we'll connect address 14 to the other input of this nan gate down here.
31:0831 minutes, 8 secondsSo address 14 is one of these uh is this address pin up here. So there we go.
31:1431 minutes, 14 secondsThat's address 14. And that's going to come around and connect to the second input on this nan gate. Then the output of this nan gate is going to go to the
31:2131 minutes, 21 secondschip select 2 input of the 6522. So the output of this nan gate is this pin right here. And then that's going to come around to the chip select 2 pin,
31:2931 minutes, 29 secondswhich if you look back at the pin out here, chip select 2 is pin 23. So that's this pin right here. So now the 6522 is
31:3631 minutes, 36 secondsonly going to be enabled when address 15 is zero and address 14 is one because that's what this logic does. Next we can
31:4431 minutes, 44 secondsconnect address 13 from the microprocessor over to the chip select one input of the 6522.
31:5131 minutes, 51 secondsSo address 13 is also up here. It's starting to get a little bit tight, but let's see if I can get this in there.
31:5731 minutes, 57 secondsAddress 13 is then going to come down and connect to the chip select one pin.
32:0232 minutes, 2 secondsAnd chip select one is pin 24. So, right to the left of chip select 2. So, that's that one right there. There we go. And so, that's the address decode logic for
32:1032 minutes, 10 secondsthe 6522. But then we've got some other stuff down here that we need to connect as well. So, if we look at what we've got down here, you we've obviously got all the data lines, but we also have the
32:1832 minutes, 18 secondsread write signal and the clock signal, this F2. And the readwrite signal is just this signal that comes out of the microprocessor that uh says if the
32:2632 minutes, 26 secondsmicroprocessor is reading or writing data to the bus because the 6522 doesn't just do output, it does input as well.
32:3232 minutes, 32 secondsand it has a bunch of other functions that the microprocessor is going to need to be able to either read or write from.
32:3632 minutes, 36 secondsSo, we need this signal and the readwrite pin on the microprocessor is pin 34 here. So, that's right here. And
32:4432 minutes, 44 secondsthen the readwrite pin on the uh uh 6522 is over here, pin 22. So, that's down
32:5132 minutes, 51 secondshere. So, let me try and snake through here again. There we go. So, we're connecting the readwrite pin here. It's that pin down to the readwrite pin here,
32:5932 minutes, 59 secondswhich is pin 22. should be that pin there. And then we've also got the clock pin. So the clock uh signal on 6502
33:0733 minutes, 7 secondscomes in here. Remember that's where we've been connecting the the clock module here. And that goes to the F2
33:1433 minutes, 14 secondsclock pin here, pin 25 on the 6522. And that's right there. And then one other signal that we actually do need to connect that I didn't draw on here is
33:2233 minutes, 22 secondsthe reset pin. So the 6522 also has a reset pin. And you know, we would need to reset the 6522 before we start
33:2933 minutes, 29 secondsrunning any programs. So, what we can do is we can connect that reset pin up to our reset circuit here. So, that was pin 34, which is right here. And I'll just
33:3833 minutes, 38 secondsconnect that up actually to this side of the reset button. And that's the same as up here, which is, you know, this reset pin is normally tied high through this
33:4633 minutes, 46 secondsresistor. But then when we push the button, it connects it to ground over here. So, it's active low when we reset it. And by connecting it down here, both
33:5433 minutes, 54 secondssides of this switch are just electrically connected inside the switch. So this is this here is the same signal that the microprocessor is getting. And then of course we need to
34:0234 minutes, 2 secondsconnect all of our data pins. We've got D0 through D7. So we just need to connect this data bus over to the data pins on 6522. So I'll start with D0 and
34:1134 minutes, 11 secondsconnect that from the processor to the 6522 and then D1, D2, D3, D4, D5, D6,
34:2134 minutes, 21 secondsand D7. And I'll just kind of uh clean all this up. Try to make it as tidy as I can. It's a whole bunch of wires going everywhere. So, it's going to be a
34:2934 minutes, 29 secondslittle bit challenging, but hopefully I can get this a little bit neater so you can kind of see what's going on here.
34:3234 minutes, 32 secondsAnd there we go. So, that takes care of everything that we kind of uh drew out here. But, there are four more pins that we need to worry about. And that's these register select pins. So, there's register select 0, one, two, and three.
34:4334 minutes, 43 secondsAnd what those do is those are used to, well, as the name would imply, select a different register because the 6522 has
34:5034 minutes, 50 seconds16 different registers that you can address uh by using those four different register select pins. And it's those different registers that allow the 6522
34:5834 minutes, 58 secondsto do all the different functions that it has. And for this video, really the only thing we care about is the output register A and B. Because remember, if we go back to the pin out here, we've
35:0735 minutes, 7 secondsgot eight bits here for port A, you know, port A 0 through through 7 and then port B 0 through 7. And the way
35:1435 minutes, 14 secondsthat we output data to either port A or port B is by using these register select pins here. So if they're all zeros, then we're outputting to register B. If uh
35:2335 minutes, 23 secondsit's 00001 uh then we're outputting to register A. But actually with the 6522 the that port A and port B can be used
35:3035 minutes, 30 secondsfor input as well. So they're they're input or output. And the way you tell it whether it's input or output is with this data direction register. So there's a data direction register for B and a
35:3935 minutes, 39 secondsdata direction register for A. And you can write a value uh to those registers to tell it which bits of of port A are
35:4635 minutes, 46 secondsinputs and which bits of port A are outputs. And same for port B. So, so all 16 of these pins we can, you know, select individually to be either input
35:5335 minutes, 53 secondsor output. And you do that with these data direction registers. So, we want some way from the microprocessor to be able to set values into each of these different registers. And the way I'm
36:0236 minutes, 2 secondsgoing to do that is by connecting these register select uh pins to the address pins coming from the microprocessor.
36:0836 minutes, 8 secondsSo, that way, you know, we've got our address decode logic here that says enable the 6522 when we're at address 6000. And I said we're going to ignore
36:1536 minutes, 15 secondsthe rest of these address pins. So, really, it's not just address 6,000.
36:1936 minutes, 19 secondsThere's a whole bunch of addresses where where the 6522 is going to be active.
36:2236 minutes, 22 secondsAnd that's going to include address 6000 where uh you know address 0 through 3 are all zeros, but also 60001 where
36:2936 minutes, 29 secondsaddress 0 is a one or address 60002 where address 1 is a one or 60003 and so on. So actually the way we're going to
36:3736 minutes, 37 secondstalk to the 6522 is not only just at address 6000, but 60001 2 3 4 5 6 7 8 9 abcde E and F. So we'll actually have 16
36:4636 minutes, 46 secondsdifferent addresses uh that the microprocessor will be able to address by using both the decode logic here to enable the 6522 when we're kind of you
36:5436 minutes, 54 secondsknow in in the right range but then also use these low order address bits to select the specific register that we want. So for example, if we want to set
37:0237 minutes, 2 secondsthe data direction for the port B, then we would write to address 602. And then, you know, once we've configured port B
37:0937 minutes, 9 secondsfor output, if we want to actually output something there, well then we can write to address 6,000 and it'll output to port B or 60001 to output to port A.
37:1837 minutes, 18 secondsSo let's hook that up. Address Z will go to register select zero. Address one will go to register select one. Address two to register select two. And address
37:2737 minutes, 27 secondsthree to register select three. And there we go. So, we've got our register select pins all hooked up. We've got a reset pin hooked up. We've obviously got all of our data pins hooked up. Uh we've
37:3537 minutes, 35 secondsgot a clock pin and our two chip select pins and our readwrite pin. And that should be everything we need to get the 6522 to to work in terms of being able
37:4337 minutes, 43 secondsto output data on the port A and port B here. But, of course, we actually want to see what's being output on port A and port B. Let's uh hook up some LEDs. So,
37:5237 minutes, 52 secondsI'm just going to temporarily stick uh eight LEDs over here so we can just monitor, you know, eight of the output bits. And then I'll connect the negative
37:5937 minutes, 59 secondsside of each LED to ground through a 220 ohm resistor. And you can tell the negative side of the LED because it's usually the one with the shorter leg.
38:0638 minutes, 6 secondsAnd it's also the one with the flat side and the plastic. And so then the positive side of the LED, I'll just hook up to the eight pins of port B, which are pins uh 10 through 17.
38:1738 minutes, 17 secondsSo there we go. So now if we write anything to port B, we should see it latched on the output here. And we should see that show up on the LEDs. So now let's try to write a program that
Chapter 11: Running a functional program
38:2538 minutes, 25 secondswill output something to those LEDs. And before I go too much further with this, what I'm going to do is is kind of reformat this. So instead of assigning each bite like this, uh what I'll do is
38:3338 minutes, 33 secondsdefine an array up here. Then we just list out the op codes and everything for each instruction.
38:4138 minutes, 41 secondsAnd so this is the same thing up here that I had down here. So I'll just get rid of all this.
38:4638 minutes, 46 secondsAnd now the ROM is going to be the code plus whatever padding is needed to get it up to 32,768 bytes in total length. And so that's
38:5438 minutes, 54 secondsactually going to be 32,768 minus the length of the code. And so far, I haven't actually changed anything about how this code works. It's still
39:0139 minutes, 1 seconddoing exactly what it was before. So this first part up here, these first two bytes, this is essentially a a load A of
39:0939 minutes, 9 seconds42 hex. And then this next line is a store A at address 6,000. And so this is exactly what we had before. Haven't
39:1739 minutes, 17 secondschanged anything. It's just a little bit more of a compact way to write it. So, as we write more code, hopefully it'll be a little bit easier to follow. But we we don't want to start out by writing a
39:2539 minutes, 25 seconds42 to address 6000 because the first thing we actually need to do is set the data direction for the register. So, for port B, which is what we're using, the
39:3239 minutes, 32 secondsdata direction register is register number two. So, we want to write to register 2, which we'll be able to get to at address 60002. And the way this
39:4039 minutes, 40 secondsworks is if we look at the how the data direction registers work, you can see that if we set a bit to one in the data
39:4839 minutes, 48 secondsdirection register, that sets that pin for output. And if we set it to zero, that sets that pin for input, right?
39:5439 minutes, 54 secondsBecause port B itself has actually got eight pins here. And we can set each of these pins each each of these eight pins for input or output individually. Now,
40:0340 minutes, 3 secondsin our case, we want to set them all as output. So what we want to do for our our direction is set each bit of the direction register to a one for output.
40:1140 minutes, 11 secondsAnd basically what that would look like is the data direction register B. So at address 602, we want to write something that's all ones, which is going to be FF
40:2040 minutes, 20 secondsin hexodimal. And really we've kind of almost got the code here that we need.
40:2540 minutes, 25 secondsWhat we just need to change is is load FF into the A register. And I'll update the comment as well. And then instead of writing that to address 6,000, we want
40:3240 minutes, 32 secondsto write that to address 60002. And then of course the address is little Indian. So it's going to be 02 followed by 60.
40:3940 minutes, 39 secondsSo we're loading FF into the A register and then we're storing that at address 60002. And what that's going to do is it's going to put an FF in the data
40:4640 minutes, 46 secondsdirection register B to say that all of the pins for the B register are output.
40:5040 minutes, 50 secondsNow we can actually output something to the B port which is register number zero. So that's actually going to be address 6000. And we can basically copy
40:5840 minutes, 58 secondsthis same code. So, I'm going to copy both of these lines and then change it so that we load some different value.
41:0441 minutes, 4 secondsUm, so perhaps I'll load 55 and then store that at address 6,000.
41:0841 minutes, 8 secondsAnd I'll update the comments over here as well. So 55 and 6,000.
41:1441 minutes, 14 secondsAnd so now what this code will do is after it sets the data direction uh to output for register B, it'll write a 55hex to register B. And 55 hex in
41:2241 minutes, 22 secondsbinary is just going to be 0 1 0 1 0 1 0 1. So it's just going to alternate uh the the LEDs on and off. And if we want, we can write different patterns. So I
41:3141 minutes, 31 secondscan just copy this again. And once it's written that 55, we can load in some different value. So I'll just say a a which is also one 0 1 0 1 0 1 0, but
41:4041 minutes, 40 secondsit's the the other one zeros. So it'll sort of flip flip all the bits. And let me update the comment here as well. And so then that'll change what's going out uh that port and change change what the
41:4841 minutes, 48 secondsLEDs are set to. And so the next thing I'm going to do is is create a loop so that once we're done, you know, loading 55 and and writing that out to the port and then loading aa and writing that out
41:5741 minutes, 57 secondsto the port, um, what I want to do is is just have the program loop back up and write out the 55 again. And to do that, we need another op code. We need the op
42:0642 minutes, 6 secondscode for the jump instruction. And there is a jump instruction here. Jump to new location. And if we're going to give it a full memory address, the op code for
42:1442 minutes, 14 secondsthat jump is 4 C. So I'll add another op code here. 4 C and then we have to give it the address to jump to. Um, and what
42:2342 minutes, 23 secondsI could do is I could do uh 00 800 and remember 000 that's going to be interpreted as 800 0 which is the start
42:3242 minutes, 32 secondslocation of our program. So this would actually jump right back up to the top of the program and just keep looping, right? So this is essentially a jump
42:4042 minutes, 40 seconds8,000. But if we don't want to jump all the way to the top because we don't actually need to reinitialize the the port as output here in the first two lines here that's that's what they do is
42:4842 minutes, 48 secondsjust initialize the port. We only need to do that once. So really we want to jump to this point here. And so if this is at location 8,000 in memory this will
42:5642 minutes, 56 secondsbe 80001 8002 80003 8004 805. So we could actually just jump to 805.
43:0343 minutes, 3 secondsSo that's what I'm going to do. So this will be a jump to 805. And that'll be our program. And so this program is going to start out by initializing the
43:1043 minutes, 10 secondsthe B port to all output. And then it's going to write a 55 to the B port. It's going to write an AA to the B port. And then it's just going to loop back up and
43:1843 minutes, 18 secondswrite a 55 AA 55 AA. And just continually go through a loop writing those two values, flipping back and forth. So let's save that and then flip
43:2643 minutes, 26 secondsback over and generate the ROM file by running it. And we've got a syntax error. Oh boy. And let's see what do we do wrong here. Oh, did I forget a parenthesy? I think I did.
43:3643 minutes, 36 secondsSave that and uh try again. There we go.
43:3843 minutes, 38 secondsAnd now if we do hex dump, we can take a look at our program. And so here we have our program, the A9 FF. That's a load a FF. And then this is our store A to
43:4743 minutes, 47 seconds60002. And then we have our load A of 55. And then a store A to 6,000. And
43:5343 minutes, 53 secondsthen a load A of A and then a store A to 6,000. And then 4 C is a jump to uh
44:0144 minutes, 1 second8,05, which should jump back to this location here. And then the rest is all just padded with those e EAS no op instruction. In this case, we aren't actually going to execute any of them
44:1044 minutes, 10 secondsbecause we're going to start here and then as soon as we get to the jump, we're going to we're going to stay in the program here. So we we actually could fill this with anything. It doesn't really matter. Um and then of course here we have our our reset vector
44:1844 minutes, 18 secondsthat says, "Hey, start start executing at at location 8,000." So that all looks good. So let's get the ROM out of here and reprogram it.
44:2844 minutes, 28 secondsThere it goes.
44:3044 minutes, 30 secondsAnd that's done. So I'll put the ROM back in the circuit. And then I'll need to hook the clock and power and everything back up in order for it to work. And I guess I could also hook up
44:3944 minutes, 39 secondsthe Arduino if we wanted to monitor step by step. But you know what? I'm going to I'm feeling lucky. So I'm going to just power it up and see if it works. So
44:4644 minutes, 46 secondslet's plug in power here. And I'll start the clock. And we may need to reset everything.
44:5544 minutes, 55 secondsHey, there we go. That looks like it's working.
44:5944 minutes, 59 secondsThat is exactly what I expect that program to do. So, it's writing the the 55 and then the AA and 55 and AA. So,
45:0645 minutes, 6 secondsit's it's writing both of those. Uh it's obviously configured this port for output since it's outputting something and and the loop is working. It's
45:1345 minutes, 13 secondsjumping back and and repeating. And of course, if we did want to watch it step by step, we could hook the uh the Arduino back up. So, let me let me
45:2045 minutes, 20 secondsactually do that just to show you. So, of course, I have to hook up all 16 address lines. And this is getting a little bit tighter, a little harder to do now. So, those are the address lines.
45:3145 minutes, 31 secondsAnd then uh next I'll hook up the data lines, all eight of those. Then we've got the readwrite line and of course the clock signal. And then the Arduino of course needs its common ground.
45:4245 minutes, 42 secondsSo with that, I'll power up the circuit.
45:4445 minutes, 44 secondsUh reset it. Hold down reset and stop the clock so we can single step everything. So now it should be reset.
45:5045 minutes, 50 secondsAnd if we go back to our serial monitor for the Arduino, we'll clear the output and let's start single stepping. So, of course, the first seven clock cycles are going to be the initialization.
46:0046 minutesSo, there we go. And then the next two are going to read the reset vector. So, FFC and FFTD, we read that reset vector
46:0746 minutes, 7 secondsof 0080, which is really going to be 800 0. So, that's the next address we're going to go to. So, there's address 8,000. And we're reading an A9, which is the load A instruction.
46:1946 minutes, 19 secondsAnd next, we get FF. So, we're loading FF into the A register. Then, we get the 8D, which is store A. And the next two bytes will be the address to store to.
46:2746 minutes, 27 secondsAnd so we get 0260. So it's going to store to address 602, which will be the data direction register in the 6522 chip. So in the next clock cycle, we'll
46:3446 minutes, 34 secondsactually see that store operation happen. And there it is. So we're writing now FF to address 602. So that should set that port to be all outputs.
46:4246 minutes, 42 secondsSo next, you know, we left off at 804.
46:4446 minutes, 44 secondsSo we're going to read 805 as the next instruction. And there it is. And here we're reading an A9, which is a load A again. And in this case, we're loading
46:5346 minutes, 53 seconds55 into the A register. Then we get 8D for store A. And so the next two bytes will be the address to store to. And
47:0047 minuteshere we get 0060. So that's address 6,000. So the next clock cycle here is going to write to address 6,000. And
47:0847 minutes, 8 secondsit's going to write the value 55. And of course, when we do that, that's actually setting that output port. So we should see a write to address 6,000. We should see the value 55. And then, of course,
47:1647 minutes, 16 secondswe should see the LEDs come on as soon as we do that. And there it goes. And of course, you see the LEDs come on right away. And here's that, right? So, we're writing to address 6,000 and we're
47:2447 minutes, 24 secondswriting 55. And 55 in hex is the 010 1 0 1 01 uh that you see on the LEDs. And of course, we can keep going because after
47:3347 minutes, 33 secondsthis, after 809, it's going to just keep going, keep reading from 8,000A is going to be the next address. And there's a A9
47:4047 minutes, 40 secondsaa. So, that's a load a with an AA. And then it's going to be store a 0060.
47:4647 minutes, 46 secondsSo, it's going to store that AA in address 6000. So here we're going to see the LEDs flip. There they go. And now we see we're writing AA to address 6000.
47:5547 minutes, 55 secondsAnd then the next instruction here is 4 C. And that's the jump instruction. And it's jumping to 0580, which is if you
48:0348 minutes, 3 secondsflip that around, it's 8005. So then the next address we'll see it read from is 805. And here it's doing that load A again. And it's just going to keep going
48:1148 minutes, 11 secondsthrough the program. So if we just let the clock run as we saw before, the LEDs just flip back and forth. So, now that we've got a computer working that we can
Chapter 12: Future goals
48:1948 minutes, 19 secondsprogram and it's got some IO lines that we're able to control, perhaps in the next video, what we can do is use those IO lines to interface with a display
48:2748 minutes, 27 secondsmodule. Uh, something like this and maybe actually be able to write that hello world program that I've been promising for the last two videos. But
48:3448 minutes, 34 secondsin the meantime, if you're interested in following along and building your own computer, I put together a kit on my website at eater.net/6502 uh that you can get that's got all the
48:4348 minutes, 43 secondsparts for the final computer that we're building towards. Um, also there you can find information on the clock module.
48:4848 minutes, 48 secondsI've got a kit for that as well as uh any other components that you'll need for this project.

