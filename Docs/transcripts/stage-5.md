Chapter 1: Simplifying the assembly
0:000 secondsI built a simple computer and wrote a program to print hello world on the screen but the program is a bit of a mess right now it's over 150 lines of
0:077 secondsassembly language just to print hello world and see printing character by character here you know it's very repetitive because I just copy and
0:1515 secondspasted the code to print each character over and over again and then if we go all the way back up to the top I'm doing the same thing at the top here just to send the instructions to get there's a
0:2222 secondsdisplay module set up in the first place so let's simplify this by moving this code here for sending an instruction into a subroutine that we could just
0:2929 secondscall with a single line of code each time we need to so I'm gonna copy all of this and paste it way down here at the bottom of the program so this is all the way at the bottom I'll paste that same
0:3737 secondscode and then I'll add a label here called LCD instruction and except I'll spell it right and I'm calling an LCD
0:4545 secondsinstruction because this is the code that sends an instruction or whatever instructions in the a register to the LCD module so back up at the top here
0:5252 secondshere's here we're sending some instructions and we're loading the instruction into the a register and then instead of having all this code here we
1:011 minute, 1 secondjust say jsr which has jumped to subroutine LCD instruction so this will load the instruction into the a register and then jump down to the bottom here to
1:101 minute, 10 secondsthis LCD instruction section here and execute all this code here which actually sends that instruction to the LCD then at the end of this we can say
1:181 minute, 18 secondsRTS which means return from subroutine which will exit the subroutine and then jump back up wherever we came from so if we go back to the top here that'll jump
1:271 minute, 27 secondsup here too to where we just finish this this jump subroutine instruction and the nice thing is that we can reuse that subroutine for each of the instructions
Chapter 2: Factoring out character output
1:351 minute, 35 secondswe need to configure the LCD so instead of doing all this we get rid of that and say jsr i'll see the instruction and then same thing here this is another
1:431 minute, 43 secondsinstruction so we can get rid of all that and add another jump to subroutine LCD instruction it's now it's easier to follow this code because because here
1:521 minute, 52 secondsyou know this is all the code to initialize the LCD module and you can check out my last video where I go into what each of these instructions do and what each of these bits are for but if
2:002 minutesyou watched that video and know what these bits mean then hopefully this code is pretty clear about what it's doing and of course you know I've also got the comments over here which should help assuming they're correct and then of
2:082 minutes, 8 secondscourse we can do the same thing for actually printing the letters so all of this code here prints the letter H from the a register so I can copy all that down into a subroutine
2:172 minutes, 17 secondsdown here at the bottom as well and I can call that print character and it's pretty similar to the subroutine for the
2:242 minutes, 24 secondsLCD instruction it's just we've got this register select bit set here but again at the end we need the return from subroutine instruction to exit the
2:322 minutes, 32 secondssubroutine and go back up to the main program and so now if we go back up here we can replace all of this with just a
2:402 minutes, 40 secondsjump subroutine print character and I'll go ahead and do that for each letter in the entire message and you can see this
2:472 minutes, 47 secondsis gonna significantly reduce the amount of code we need to send each letter since most of the code we started with was just repeating those same commands to send a letter to the display and now
2:562 minutes, 56 secondsthat's been factored out into that subroutine so now this is what we're left with and it's an it's a lot shorter and also I think a lot more clear about
3:033 minutes, 3 secondswhat it does and a thing with assembly language is there's a direct correlation between the assembly code that you write and the machine code that runs so let's
Chapter 3: Assembling and testing
3:113 minutes, 11 secondssave this and if we look at the machine code we started with yeah this is all the assembled machine code you can see there's a fair amount of it now let's
3:183 minutes, 18 secondsrun the assembler on our modified code and now if we look at the new code that we generated see this is on his is a lot shorter that means it's also going to
3:263 minutes, 26 secondstake up a lot less room in the ROM or wherever we're running it from now there I guess there is a trade-off in the sense that jumping to and returning from the subroutines will take a few extra
3:343 minutes, 34 secondsclock cycles to execute so technically this code will run slightly slower than we had before but that you know there's
3:413 minutes, 41 secondsa huge improvement in size so you know I think that's a fine trade-off to make now I've got the EEPROM in the programmer and this is just writing the new code to it and it's done so let's
3:513 minutes, 51 secondsput the EEPROM back in the circuit and it should work the same as before because we haven't changed the functionality at all we've just factored out that repetitive functionality into
3:593 minutes, 59 secondsinto those subroutines so I'll power this back up and then I'll reset it here
4:074 minutes, 7 secondsit should work just the same as before and we should see it print hello world on the screen although it looks like maybe it's not working I try resetting
4:164 minutes, 16 secondsit again and yeah it's not working so what's going on here what what we can do is is step through the program
Chapter 4: Debugging with Arduino
4:244 minutes, 24 secondssee and try to see what's going on and in order to see exactly what's happening I'll connect up a bunch of pins from this Arduino mega that I've used in some
4:314 minutes, 31 secondsof the previous videos and so here I'll connect a 16 pins from the Arduino to 16 address lines which will let us use the
4:394 minutes, 39 secondsArduino to see exactly what value is on the address lines at all times and then I'll connect another 8 pins up to the 8
4:464 minutes, 46 secondsdata lines on the bus so we can also see what data is on the bus at any point in time and then I'll hook up one more
4:534 minutes, 53 secondssignal here to the read/write pin to see whether the processor is reading from or writing to the bus and then finally I'll hook up a signal to the clock pin
5:015 minutes, 1 secondbecause you know I've got the Arduino program to read all these other pins just at that moment when the clock signal pulses so we can follow each clock cycle and then of course we'll
5:105 minutes, 10 secondsneed a common ground connection between the computer and the Arduino so let's plug the Arduino in and then power up
5:165 minutes, 16 secondsthe computer and this is the same Arduino code from the first video in this series if you want to know more
5:245 minutes, 24 secondsabout how it works but if I pop open the serial monitor here we can see yeah there goes so it's definitely doing
5:325 minutes, 32 secondssomething and this first column here tells us what address the address lines are on so this is the first 16 wires that I hooked up there and shows us the
5:395 minutes, 39 secondsaddress bus the next 8 bits here the second column shows us the data bus and then we've got the address bus here just
5:465 minutes, 46 secondsin hexadecimal and over on the right this is the data data bus in in hexadecimal and then this column here is either R or W to show whether the
5:545 minutes, 54 secondsprocessor is reading or writing to the data bus so let's hold down reset now and then to stop the clock and then I
Chapter 5: Stepping through the code
6:026 minutes, 2 secondscan clear the output here and then it takes 7 clock cycles for the processor to initialize so I'll step through 7 clock cycles and incidentally when I
6:106 minutes, 10 secondsmade this circuit to do the single stepping I think I may have made the pulse with a little bit too short so it still does sometimes bounce when you let go of the switch a quick hacky
6:186 minutes, 18 secondsworkaround is just to put a point 1 micro farad capacitor right across the switch which I did here and that seems to help things a little bit but in any event after that initialization it then
6:276 minutes, 27 secondsreads the reset vector and gets eight zero zero zero so it's going to jump to address eight zero zero zero which is the start of our program if you didn't
6:356 minutes, 35 secondsfollow all this you know that's that's fine I cover all this in the first few if you want to go back and watch that but in any rate at this point we're at address eight zero zero zero and we're
6:426 minutes, 42 secondsreading a nine which is the first load a instruction because you know a nine is the opcode for load a so if you keep going here we get load a ffs and then
6:506 minutes, 50 secondseight D is store a and so that's a store a six zero zero two and that's this store a DDR B and so that on the next
6:576 minutes, 57 secondsclock cycle we see it writing that FF to address six zero zero two and if we keep going we get load a easy row and then
7:057 minutes, 5 secondsstore a six zero zero three so that's the story a DDR a and now we can see it writing that easy row to address six
7:127 minutes, 12 secondszero zero three the next we get load a thirty eight and that's our our first instruction that we want to send to the LCD so so far so good and now we're
7:217 minutes, 21 secondsreading to zero and that should be the the jump to subroutine and and you know if we look at the data sheet that that is indeed correct to zero is is the
7:297 minutes, 29 secondsopcode for jump to subroutine ok so then next we expect it to read the address to to jump so it's reading five D and then
7:377 minutes, 37 secondsfive T again but this is this is sort of interesting so for some reason it's now at address zero one two four and it's
7:467 minutes, 46 secondsreading and it's I don't know where it's getting this five D from but after this jump to subroutine I would expect it to read two bytes I would expect it to read
7:547 minutes, 54 secondsa byte from 8 0 0 D + 8 0 0 e because that's where the address to to jump to is but instead it's going to this 0 1 to
8:028 minutes, 2 seconds4 which which is sort of weird so so let's keep going so wait a minute now what's it doing so now it's it's still
8:118 minutes, 11 secondsat that address 0 1 2 4 but now it's writing and it's writing 8 0 and if we go one more clock cycle now we see it's
8:188 minutes, 18 secondsyou know address 0 1 2 3 and it's writing 0 E so so what's up with this you know we have this jump subroutine
8:258 minutes, 25 secondsinstruction and then it seems to have read half of the address to jump to but then it's going into the these other addresses and it's you know looks like
8:338 minutes, 33 secondsit's writing something to those addresses so so what's up with that well let's let's actually keep going to a couple more steps so now if I go one more step it actually seems like it's
8:418 minutes, 41 secondsmaybe back on track here right because we had 8 0 0 see it's reading the opcode for the jump to subroutine then 8 0 0 d
8:498 minutes, 49 secondsit's reading 5 D and then 8 0 0 eventually after all this weirdness it's reading 8-0 and that part seems right
8:578 minutes, 57 secondsbecause we have a jump subroutine and then if you look at this 5 D and this 8 0 that's the address that's jumping too and those are the next two bytes after
9:059 minutes, 5 secondsthe instruction so so that sort of makes sense jump subroutine to 8:05 D that sounds right and in fact if we go one
9:129 minutes, 12 secondsmore step here we end up at address 8:05 D which is which is the X at the beginning of our subroutine so this this is doing the right thing but it's doing
9:209 minutes, 20 secondssomething else kind of weird here with this address 0 1 2 4 and it's writing some data there so what's going on with that and what it's doing here
Chapter 6: Understanding the stack
9:289 minutes, 28 secondsparticularly these 2 clock cycles here is is actually really important you know because we're jumping to a subroutine and the way we expect this to work if I
9:369 minutes, 36 secondsif I go back to the code here you know we are at this point here so we're doing this jump subroutine to LCD instruction
9:449 minutes, 44 secondsand LCD instruction apparently the address for that is this 8 0 5 D and we have our eventually reading that right so we're reading the the jump subroutine
9:539 minutes, 53 secondsinstruction so that's the jump subroutine here and then the the label or the address to jump to is LCD
10:0010 minutesinstruction and it's going to read that you know the instruction was at a 0 0 C so it's going to read 8 0 0 D and then eventually 8 0 0 e to get that address 8
10:0910 minutes, 9 seconds0 5 D and then it jumps to 8 0 5 d and then 8 0 5 D is LCD instruction so that's all the way down here so this LCD
10:1810 minutes, 18 secondsinstruction the first instruction there should be store a and so if we look here it's 0 5 D we're reading an 8 D and 8 D is in fact the opcode for a store a but
10:2710 minutes, 27 secondsyou know what's going on here what's going on here in the middle here what is this writing what is this 0 1 2 4 0 1 2 3 what is all
10:3510 minutes, 35 secondsthat nonsense well what's going on is once we get down to this LCD instruction we've jumped down here we're going to start executing all this stuff and then eventually we're going to get to this
10:4210 minutes, 42 secondsreturn from subroutine and we're going to need to somehow find our way back up to where we started up here when we called that subroutine so that we can
10:5010 minutes, 50 secondscontinue executing our program and so what address is it need to jump back to that's the that's the question because the the return from subroutine doesn't
10:5810 minutes, 58 secondsit doesn't give an address it just says return from wherever you came from so the processor actually has to keep track of where we came from and that's what it's doing with these
11:0711 minutes, 7 secondsextra clock cycles here and specifically what it's doing is it's writing it's writing this this 8 0 0 e which is the
11:1511 minutes, 15 secondsreturn address that we're going to have to return to because this 8 0 0 e is actually the last address that we that we came from so you saw what really what
11:2411 minutes, 24 secondsthe processor is doing is it's taking a couple extra clock cycles here to save that address so that we can return back to it and so it's it's it's writing this
11:3211 minutes, 32 seconds8 0 0 e somewhere in memory so that we can get back to it so let's keep stepping through the code here so at this point we're in the subroutine so we
11:3911 minutes, 39 secondsread a store a 6 0 0 0 which is port B and we see it write the instructions who address 6 0 0 0 we have a load a 0 and a
11:4811 minutes, 48 secondsstore a 6 0 0 1 which is port a and there's the 0 being written 2 6 0 0 1 we have load a 8 0 which is the enable
11:5711 minutes, 57 secondsbit and a store a 2 6 0 0 1 again to set the enable bit and there it goes we see the top bit here getting set to address
12:0512 minutes, 5 seconds6 0 0 1 then a load a 0 again and another store a 6 0 0 1 and there we see the 0 going out to six zero zero one
12:1312 minutes, 13 secondsagain clearing that enable bit and that's the whole sort of dance we need to go through to send an instruction to the LCD like I talked about in the last video and so that all seemed to work
12:2112 minutes, 21 secondsjust fine and so here we are at the the next address you know 8 0 6 F where we're reading 6 0 hex and 6 0 is the
12:2912 minutes, 29 secondsinstruction for return from subroutine so what do we expect this to do well it should jump back to that return address
Chapter 7: Identifying the crash cause
12:3612 minutes, 36 secondsthat we saved up here this 8 0 0 e so we'd actually expect it to jump to 8000 F which would be the next instruction to
12:4312 minutes, 43 secondsexecute after the the subroutine so it should somehow jump back to this 8 0 0 e so let's keep stepping forward and see what it does so if we step forward and
12:5212 minutes, 52 secondsactually he doesn't seem to do anything it just kind of advances to the next you know after 6 F it goes to 7 0 which is just the next memory location and it's
13:0013 minutesreading you know this 8 D which I guess is whatever instruction is there I don't think it's actually reading this to execute that instruction I think the processor is actually is taking a couple
13:0813 minutes, 8 secondsextra clock cycles here you know to do some internal stuff so I don't think that just because we see this on the bus that it's it's actually going to try to
13:1513 minutes, 15 secondsexecute that and if we keep going we see now it actually is reading from address zero one two two the next clock cycle it
13:2313 minutes, 23 secondsreads from zero one two three and then 0 1 2 4 and if you remember that 0 1 2 3 0
13:3013 minutes, 30 seconds1 2 4 that's where this return address was saved so up here when we actually jumped into the subroutine the processor
13:3713 minutes, 37 secondssaved that return address at address 0 1 2 4 and 0 1 2 3 so I save that 8 0 0 ii and so now down here it seems like it's
13:4513 minutes, 45 secondstrying to get that return address back so that it can return which makes a ton of sense but we've got a problem and the problem is that it's not reading that same address back that it's saved
13:5413 minutes, 54 secondsup here so it saved this 8 0 0 e by writing it to those two addresses but down here when it when it reads from those addresses it sits risk reading
14:0114 minutes, 1 secondthis ad and and this is our problem this is why our program doesn't work and the problem is that we actually don't have any hardware that responds to address 0
14:0914 minutes, 9 seconds1 2 3 or 0 1 2 4 there's nothing at this address so when the processor writes to address 0 1 2 4 0 1 2 3 up here it's not
14:1714 minutes, 17 secondsactually writing to anything it's just sort of throwing it out on the bus but nothing there's no hardware responding to it there's no no there's no memory there's nothing that's that's doing
14:2614 minutes, 26 secondsanything with that and so then when it tries to read it back down here is not actually reading from anything it's just getting whatever happens to be on the bus and that's why our program doesn't
14:3314 minutes, 33 secondswork you know the probably the processor is trying to save the return address but our computer doesn't actually have any RAM in it yet so so it doesn't work and so it gets this far but when it tries to
14:4214 minutes, 42 secondsreturn from the subroutine with this return 6 0 instruction it tries to read the return address and it gets this 8 D
14:4914 minutes, 49 seconds8 D and if we step once more you can see it jumps to 8 D 8 D so it thinks it's jumping back to where it should but it's
14:5814 minutes, 58 secondsit's not it's jumping to some other just sort of arbitrary address is definitely not going to be our program anymore and so if we keep going it's just going to do all kinds of other weird weird and
15:0715 minutes, 7 secondswild things but none of this is anything that we want so one question you might be wondering is why is it trying to write the return address to 0 1 to 4 and
15:1615 minutes, 16 seconds0 1 2 3 you know where did arrow 1 to 4 come from where does ero 1 2 3 come from where do these addresses come from
Chapter 8: Stack pointer operation
15:2315 minutes, 23 secondswell the datasheet for the processor it says the stack may use memory from 0 1 0 0 through 0 1 FF and this is something
15:3115 minutes, 31 secondsthat's just hard-coded into the way that the 6502 microprocessor works is these particular addresses are reserved for this thing called the stack and the way
15:3815 minutes, 38 secondsthat a stack works is you've got these 256 addresses from 0 1 0 0 through 0 1 FF in memory and then you've also got a
15:4615 minutes, 46 secondsprocessor register called the stack pointer that is pointing to one of these addresses so this is actually going to be an 8-bit pointer but if it has the
15:5415 minutes, 54 secondsvalue of 2 4 for example then it would be pointing to this address 0 1 2 4 because you know all of the stack is going to be 0 1 something so if the
16:0216 minutes, 2 secondsstack pointer is is 2 4 then it's going to be pointing to 0 1 2 4 in memory and then when we do that jump to subroutine it pushes the return address on to the
16:1116 minutes, 11 secondsstack so we're going to put the return address of 8 0 0 e onto the stack that's
16:1816 minutes, 18 secondsa 0 but then also each time it pushes a value onto the stack it decrements this stack pointer so now there our stack pointer is pointing up there that way if
16:2616 minutes, 26 secondswe're inside one subroutine and we want to call another subroutine we can you know push another return address onto the stack and kind of keep going and
16:3316 minutes, 33 secondskeep calling all sorts of subroutines we can even push our own data onto the stack you know as long as we're careful to pull it off the stack in the opposite order that we push it on the stack can
16:4216 minutes, 42 secondsactually be a really handy place to temporarily store data so for example with our subroutine here to send an instruction to the LCD the subroutine
16:5116 minutes, 51 secondsstarts by we actually load something into the a register and then call the subroutine and if we look in the subroutine you know it's going to use what's in the a register flips this one
16:5916 minutes, 59 secondshere but it's also going to overwrite what's in the a register in order to toggle the enable bit here so something to be aware of is that up here where we
17:0717 minutes, 7 secondscall this subroutine we're loading something in the a register and then we're calling the subroutine well when that subroutine is done executing this value is not going to be in the a
17:1617 minutes, 16 secondsregister anymore because the subroutine modifies it and in our case that's fine you know we're putting something else in a register right away anyway so it doesn't doesn't really matter but if we
17:2317 minutes, 23 secondswanted to down here in the subroutine what we could do is push the value in a register onto the stack and then what
17:3217 minutes, 32 secondsthat would do is it would put that value I think it was 3/8 or something whatever that value was it would put that on the stack and then move the and then decrement the stack pointer again and so
17:4017 minutes, 40 secondswe have this extra value for what our a register was when we called that subroutine then of course we have to be very careful that before we return from the subroutine we need to pull that
17:4917 minutes, 49 secondsvalue off the stack and put it back into the a register and so what this pull a will do is after we've used the a register to toggle the enable flag here
17:5717 minutes, 57 secondsit'll pull a value off the stack which in this case is going to be this 38 it's going to pull that off the stack and it's going to increment the stack pointer and then that 38 will get put
18:0618 minutes, 6 secondsback into the a register here so by pushing the a register onto the stack at the beginning of the subroutine and pulling it off the stack at the end of the subroutine that means that when we
18:1418 minutes, 14 secondscall the subroutine up here when we when we do this jump to subroutine when we get to the next statement here in our in our program that a register will have
18:2318 minutes, 23 secondsthe same thing that it had before we call the subroutine if we cared about that you know in our case we don't actually really care about that so I'm gonna go ahead and delete both of these
18:3218 minutes, 32 secondslines because they do add a couple extra clock cycles to the the program and you know there's just no need if we push a
18:3918 minutes, 39 secondsonto the stack and don't pull it off before the return here that would be bad because instead of returning to the correct address you know eight zero zero
18:4718 minutes, 47 secondse if the stack pointer is off you know because we didn't pull it top value off the stack then the return instruction would think we need to return to you
18:5518 minutes, 55 secondsknow zero e 3 eight so we'd end up jumping to some other random memory address you know the 0 3 e 3 8 or whatever and of course that wouldn't be
Chapter 9: Initializing the stack
19:0319 minutes, 3 secondsgood because who knows what's at that address so we always have to be careful about not pushing stuff onto the stack that we don't pull off later in the in
19:1019 minutes, 10 secondsthe reverse order we also have to be careful because on the 6502 like I said the stack is always starts at you know address 0 1 0 0 and goes through 0 1 FF
19:1919 minutes, 19 secondsso it's just 256 bytes so if we end up you know pushing more than 256 bytes onto the stack you know if we're calling more functions so you know we call this
19:2819 minutes, 28 secondsfunction maybe we push this value on the stack and maybe within this function we call another function and so we have to you know push another address onto the
19:3519 minutes, 35 secondsstack and maybe that function calls another function you know if we if we got convoluted enough or maybe we had some recursion or something we could get
19:4219 minutes, 42 secondsin a situation where you know we keep pushing more and more stuff onto the stack and of course we get up to 0 1 0 0 and then if we were to decrement the
19:5019 minutes, 50 secondsstack point we just wrap around 2ff and so we'd end up down here at 0 1 FF and we could keep pushing stuff onto the stack and all of
19:5919 minutes, 59 secondsthis would be fine up until the point where the stack pointer wraps around and we're about to push something onto the stack that overwrites stuff we already had on the stack if that happens that's
20:0820 minutes, 8 secondsnot good that's what we call a stack overflow because here you know if we ended up pushing something else on to the stack maybe there's another function call you would con gone down the rabbit
20:1620 minutes, 16 secondshole here and we have another function call we pushed that return address onto the stack it would overwrite this return address and everything would seem to be
20:2420 minutes, 24 secondsworking fine because we would return from that function and we would you know return from the right address and we return from whatever called it and we'd pull off whatever else we've had on the
20:3220 minutes, 32 secondsstack and it would just kind of keep wrapping around till we got to FF and then when it incrementing when we pulled something else off the stack it would wrap back around to 0 0 and we could
20:4220 minutes, 42 secondskeep pulling stuff off the stack all of this would work fine until we get to this point where we've overwritten stuff from that very first function call and so when we return from that very first
20:4920 minutes, 49 secondsfunction call we wouldn't have the correct return address here and that would be bad and you know who knows what would happen so we definitely wanna be careful to avoid a stack overflow
20:5820 minutes, 58 secondssituation like this because they can be very difficult to to troubleshoot now you might also be wondering you know we've got this stack that goes from 0 1
21:0521 minutes, 5 seconds0 0 through 0 1 FF you know why do we start pushing data at 0 1 2 4 you know we're you know why would the stack
21:1221 minutes, 12 secondspointer start here and not you know anywhere else well it's because the stack pointer just happened to start out at 2 4 it just happened to be initialized with that value it's it's
21:2021 minutes, 20 secondsjust completely arbitrary when the CPU powers on what value is gonna be in that stack pointer so maybe a good thing to do would be at the beginning of our
21:2821 minutes, 28 secondsprogram or you know right when the CPU powers up and initializes you know to initialize the stack point or to FF here so it only starts out at the top of the
21:3521 minutes, 35 secondsaddress range and then the nice thing about that is that as we push values onto the stack you know we always look at the stack pointer and know like oh if
21:4321 minutes, 43 secondsit's pointing to you know if the stack pointer is 2 6 it's pointing here then that means that we would have you know 26 or not 26 but 2 6 hex however however
21:5121 minutes, 51 secondsmany bytes that is we would know how many bytes we have left in our stack whereas if it's down here and you know F D we'd know we have you know 254 bytes
22:0022 minutesavailable above that in our state so how do we go about putting ffs into the stack pointer to initialize it like that well if we look at our instructions
Chapter 10: Adding RAM next time
22:0822 minutes, 8 secondsyou know there's a load a instruction there's a load X instruction there's a load Y instruction but unfortunately there's no load stack or load stack
22:1522 minutes, 15 secondspointer instruction however there is if we flip over here there are some transfer instructions that work with the
22:2322 minutes, 23 secondsstack pointer so for example we have transfer where is it transfer X transfer X to stack this will let us put a value
22:3122 minutes, 31 secondsin the stack pointer from the X register which we can load so basically this has to be a two-step operation now first we
22:3922 minutes, 39 secondscan load X with FF and then transfer X to s and this will end up initializing the stack pointer to FF because we're
22:4722 minutes, 47 secondsloading that into X and then we're transferring that to this the stack pointer that'll initialize the stack pointer to FF meaning the stack pointer now starts
22:5422 minutes, 54 secondsat the end here and then as data gets pushed onto the stack the stack pointer moves up like this although usually to say the stack grows downward because the
23:0323 minutes, 3 secondsthe numbers are actually getting smaller so you know maybe I drew this upside down but you get the idea but anyway you know the reason our program isn't working is because it's trying to use
23:1123 minutes, 11 secondsthis stack but our computer doesn't actually have any RAM in it at address you know 0 1 2 3 0 1 2 4 or you know 0 1
23:1823 minutes, 18 secondsFF or anywhere and that's what I plan to fix in the next video I'll add some memory to the computer by wiring up this Ram chip and you know right now of
23:2623 minutes, 26 secondscourse we have the ROM which is read-only memory and that's where our program is stored but so far we haven't added any RAM that we can read from and
23:3423 minutes, 34 secondsalso right - yeah and so that's what we need to do so in the next video I'll add the RAM and make sure part of it is accessible at those address you know 0 1
23:4223 minutes, 42 seconds0 0 through 0 1 FF and then our computer will have memory we can write 2 which means it'll have a stack which means
23:4823 minutes, 48 secondsthat subroutine calls will work in the meantime you can check out my website at either net 6502 for more information
23:5623 minutes, 56 secondsschematics and kits which include all the parts that i've used in these videos in case you're interested in following along yourself and as always thanks to
24:0424 minutes, 4 secondsall my patrons for your support your contributions on patreon really helped me continue making this content so thank you