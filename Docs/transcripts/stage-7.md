Chapter 1: Fixing the stack
0:000 secondsbuilding a simple computer based on the 6502 processor and in previous videos we got it working and actually displaying some text but then we tried to simplify
0:088 secondsthe code to use subroutines it stopped working and it's not working because when the computer jumps into a subroutine it pushes the return address
0:1616 secondsonto the stack which is in memory and at the end of the subroutine it pulls that return address off the stack so it can jump back from where it came our problem
0:2323 secondsis that our computer didn't actually have any RAM in it so in the last video I started hooking up this Ram chip here and I've got the 15 address lines as a
0:3030 secondsgreen wires here hooked up to the address bus the eight data lines the blue here hooked up to the data bus and the right enable pin which is this
0:3939 secondsyellow wire underneath here that goes all the way over hooked up to the read/write pin on the microprocessor and so that's hooked up pretty much like this we've got the 15 address lines
0:4747 secondswe've got the eight data lines and we've got the read/write or a right enable signal hooked up here but then the RAM chips got a couple of control signals
0:5454 secondshere as well to enable it and for that we said well we can hook those up to address 14 and 15 so that when both of those are low the ram is enabled and
1:021 minute, 2 secondsthat'll ensure that the ram is enabled anytime the address is between 0 0 0 0 and 3 FFF which is the range we want to use for the RAM but then in the last
1:111 minute, 11 secondsvideo we took a closer look at the timing diagram for the RAM to take a closer look at the timing requirements for interfacing with it and then we
1:181 minute, 18 secondslooked at the timing diagram for the microprocessor as well it's kind of the interaction between these two and so that was those in the last video and what we found is that this wouldn't
Chapter 2: RAM timing logic
1:251 minute, 25 secondsactually work quite like this instead we'd have to add a little bit of logic here and this is to ensure that the chip select signal doesn't go low until all
1:341 minute, 34 secondsof the address lines are set and stabilized and then the chip select signal would go high before any of the address lines change any time we're doing a read or write particularly a
1:431 minute, 43 secondswrite to the RAM and so that's what this additional logic here does and in my last video I went over exactly why we needed this so in this video let's hook
Chapter 3: Wiring the RAM chip
1:511 minute, 51 secondsthis this extra logic up and see if we can get the RAM working I'll start with address 14 and hook that around to the
1:581 minute, 58 secondsoutput enable so address 14 is this pin here and we're gonna hook that to output enable over here and so this will ensure that the RAM is not going to output
2:072 minutes, 7 secondsanything unless address 14 is low which it has to be if we're addressing anything in that 0 through 3 ffff address range then we need to hook up
2:142 minutes, 14 secondsthe chip select and the chip select is going through these logic gates now conveniently we already have one of the logic gates hooked up already because we
2:232 minutes, 23 secondshave this address 15 being inverted through a NAND gate like this that we already did for the chip select for the the ROM and so address 15 is is coming
2:322 minutes, 32 secondsdown here and this is actually address 15 here and it's connected and if you can see it's connected to both inputs of one of these NAND gates and then the
2:412 minutes, 41 secondsoutput here is is going back up around to chip select for the ROM but we can reuse that to go to one of the inputs of
2:492 minutes, 49 secondsthis other NAND gate so I'll just hook from the output of that first NAND gate to one of the inputs of the next NAND gate with just a little tiny jumper there so that's that
2:572 minutes, 57 secondsconnection there and then this NAND gate the output of that will go to the chip select of the RAM so that's going to be the output of this NAND gate here has
3:053 minutes, 5 secondsgot to go all the way around to the chip select input of the RAM and I've got a nicely measured wire that I need to somehow feed through here and there we
3:153 minutes, 15 secondsgo so we've got one of the inputs going into this NAND gate and then we've got the output going around to the chip select over here and then the other
3:223 minutes, 22 secondsinput is going to be our clock signal and I've already got the clock signal hooked up here coming from the clock pin of the processor around to the clock
3:313 minutes, 31 secondsinput down here of the interface adapter and what I'm going to do is I'm actually to pull this this longer wire out and replace it with two shorter wires so we
3:403 minutes, 40 secondscan drop it in to this NAND gate input here as well I'll pull that clock wire out and will come from the processor
3:473 minutes, 47 secondsdown to that input on the NAND gate and then I'll have another shorter wire that goes from that input of the NAND gate
3:543 minutes, 54 secondsaround to the interface adapter clock so there we go so that restores that same connection we had before but now we've also have a clock input going into the
4:024 minutes, 2 secondsNAND gate there so now I'm using three of these NAND gates and I'm not planning to use the fourth NAND gate and it's a good practice when you're not using
4:104 minutes, 10 secondsinputs to tie them you know either high or low so they're not floating and and potentially you know hovering between high and low and causing the chip to
4:184 minutes, 18 secondsswitch on and off and which could introduce noise and such into into the rest of the circuit so it's just a good practice to tie those unused inputs high so
4:264 minutes, 26 secondsgo ahead and do that but with that you know we've got let's see we've got address 14 now hooked to output enable we've got address 15 already was being
Chapter 4: Testing the RAM
4:354 minutes, 35 secondsinverted by this first man gate and now that's going into the second NAND gate as well as the clock going to the second NAND gate and then the output of that NAND gate is coming all the way around
4:434 minutes, 43 secondshere to chip select so with that we should now have RAM in our computer which also means we should now have a
4:504 minutes, 50 secondsstack in our computer so let's let's go ahead and try to power it up and see if our program works because if we have a
4:584 minutes, 58 secondsstack our program ought to work so I'll plug this in and see our clock is running a little reset and yeah there we
5:075 minutes, 7 secondsgo our program is working and I haven't changed the the program in the ROM so it's using the jump to subroutine instruction and and obviously the return
5:155 minutes, 15 secondsfrom subroutine instruction which is what wasn't working before and it appears to be working now which which is great so yeah let's take a closer look
Chapter 5: Arduino monitoring
5:245 minutes, 24 secondsat that look let's get this out of the way and I will hook the Arduino back up so we can actually monitor step by step and see that stack operation again but
5:335 minutes, 33 secondsthis time actually see it work so I'll power this off get the Arduino back here and I'll hook the Arduino up again to monitor everything so like before I'll
5:415 minutes, 41 secondsstart by hooking up all 16 of the address lines to 16 inputs of the Arduino and then we'll hook up another 8 inputs of the Arduino to eight of the
5:505 minutes, 50 secondsdata lines and then we'll hook up the read write signal from the processor to to another input and of course hook up the clock to another input on the
5:585 minutes, 58 secondsArduino - to trigger it and then finally we need a common ground alright so that's all hooked up and it's pretty
6:066 minutes, 6 secondsannoying to hook up I have to say but in any event I will hook up the Arduino to the computer and power up the computer
6:136 minutes, 13 secondsother computer reset here and our
Chapter 6: Analyzing bus operation
6:206 minutes, 20 secondsprogram is running but I'm going to hold down reset and stop the clock that way we'll be able to single step through this and see what's going on so
6:296 minutes, 29 secondshere's the output of the Arduino serial monitor and I'll go ahead and clear that and this Arduino program that I'm running will actually let us see what's on the data and address buses for each
6:376 minutes, 37 secondsclock cycle and you can check out a previous video where I talk more about how it works anyway I'll step through the first seven o'clock cycles to let the processor initialize itself
6:456 minutes, 45 secondsand then the next two clock cycles reading fffc and FFT that reads the reset vector which is eight zero zero
6:536 minutes, 53 secondszero and we'll jump to eight zero zero zero and we'll start reading instructions so a2 is the load X and
7:007 minutesthen F F so that loads F F into the X register and this is initializing the stack pointers because the next instruction is going to be our transfer
7:067 minutes, 6 secondsX 2's and that's nine a is the opcode for that and then we get to a nine which
7:147 minutes, 14 secondsis load a and actually we see this repeated because really what's happening here is the transfer excess takes two
7:227 minutes, 22 secondsclock cycles so this first clock cycle where it looks like it's reading a nine from address eight zero zero three that is what happens to be on the bus but I
7:297 minutes, 29 secondsthink it's still executing the transfer next s instruction on that clock cycle and it's on this next clock cycle where it's actually reading the load a because
7:397 minutes, 39 secondsthen it's going to follow up with load AF F which is actually the next instruction then we have eight D which is store a and it's store a six zero
7:477 minutes, 47 secondszero two which is the address for DDR B so this is all just part of the initialization so I'm gonna go through this pretty quickly just to get to the point where we're actually calling and returning from the subroutine since I've
7:557 minutes, 55 secondsalready shown a lot of this in previous videos but anyway we're next we're gonna have a well this is actually the right so it's actually writing the FF to edit
8:038 minutes, 3 secondsor 6 or 0 to a now we're gonna read load a ez row and then store a 6 0 0 3 and so
8:118 minutes, 11 secondsnow it's going to store the ez row at address 6 0 0 3 then we have a load a 3/8 so that's the first instruction that
8:188 minutes, 18 secondswe're actually going to send to the LCD so the next instruction now is going to be the the jump subroutine opcode to 0
8:258 minutes, 25 secondsis jump to subroutine and then the address of that is going to be 8 0 6 0 or no it's not 8 0 6 0 this actually
8:338 minutes, 33 secondskind of fooled me because the 6 0 it's reading from you know address 8 0 1 0 that is going to be part of the address that we're jumping to but you can see
8:418 minutes, 41 secondsthis 8 0 is actually being read from 1 0 1 FF and that is going to be the bottom of our stack because the FF remember
8:498 minutes, 49 secondsthat is our stack pointer and so actually what we should be doing is now that we're pointing at that stack we should be writing yes eight zero one
8:568 minutes, 56 secondsone into the bottom two positions of the stack so 0 1 FF and 0 1 F E and now we're reading from 8 0 1 1 and so that 8
9:059 minutes, 5 seconds0 6 0 is in fact the address that we're jumping to for the subroutine it's just that by a pure coincidence the address 0
9:129 minutes, 12 seconds1 FF happened to have 8 0 in it and so that kind of fooled me there for a minute there's a little bit confusing because there's two things going on here
9:209 minutes, 20 secondsI talked about this in the last video but you know we're jumping to subroutine so this to 0 is the instruction to jump to subroutine and then it it needs to
9:299 minutes, 29 secondsread the address that were jumping to so it reads from the next address 8 0 1 0 so that the instruction was in 8 0 0 F so then it reads from 8 0 1 0 + 8 0 1 1
9:389 minutes, 38 secondsit reads the address that we're jumping to and so that's 8 0 6 0 I was thrown off here because it's also has to write the address that we're
9:469 minutes, 46 secondsjumping from which is 8 0 1 1 and it's writing that to 0 1 F F and 0 1 F V so it's pushing those on to the stack and
9:539 minutes, 53 secondsthen there's this extra clock cycle in here where the bus is not being used you know something internally going on in the processor because you know the
10:0110 minutes, 1 secondjump to subroutine takes an extra clock cycle for whatever reason internally so the processor is not really reading this value 8 0 from the bottom of the stack
10:1010 minutes, 10 secondsit just happens to set the address lines to that value and this happens happen to be what was in memory which which confused me there for a minute but any
10:1710 minutes, 17 secondsrate we've got our return address pushed onto the stack 8 0 1 1 and we've read the address that we're jumping to you know 8 0 6 0 so we
10:2510 minutes, 25 secondsshould now jump to eight zero six zero and there we are we're at age address aid 0 6 0 and we're reading 8 D and that's because we're down in the LCD
10:3310 minutes, 33 secondsinstruction subroutine and 8 D is the the first opcode for for store a so I'll just go through this pretty quickly so
10:4010 minutes, 40 secondswe have a store a6000 which is port b so there it is storing the 38 into port b and we have a load a 0 0 and so this is
10:5010 minutes, 50 secondsto clear that register select read/write and enable bits and then store a 6 0 0 1 which is port a and there goes storing 0
10:5810 minutes, 58 secondsinto port a so we have a load a 8 0 that's the enable bit and store a 6 0 0 1 again and there it is writing that out
11:0611 minutes, 6 secondstoo 6:01 so it's setting the enable bit and then we have a load a zero zero to clearly enable bit and store a six zero
11:1311 minutes, 13 secondszero one and there it is writing that out again and then we get to our return to subroutine instruction so six zero is returned from subroutine and so at this
11:2211 minutes, 22 secondspoint it should read back those values that it stored on the stack so it stored the return value eight zero one one on the stack at you know zero one FF and
11:3011 minutes, 30 secondszero one Fe so it should pull those back off the stack so let's see here so it jumps ahead to eight eight zero seven three and again I think this is a
11:3711 minutes, 37 secondsclock cycle that's being used internally I don't think it's actually trying to read this next instruction but now it goes to zero one FD which is where the
11:4511 minutes, 45 secondsstack pointer is pointing and then it reads from zero one Fe and zero one FF so again I think these two clock cycles here the processor is not actually using
11:5411 minutes, 54 secondsthe bus it's just those clock cycles are being used internally and this just happens to be what's on the bus but certainly for these two clock cycles here we are reading the return address
12:0312 minutes, 3 secondseight zero one one and if you watch the last video before we had the RAM installed this is where things fell apart because when we tried to read that
12:1012 minutes, 10 secondsreturn address back well it wasn't stored in the RAM because there was no RAM and so the next instruction we jumped off into some garbage address but now we're reading the correct thing back
12:1812 minutes, 18 secondseight zero one one so we should see it jump to eight zero one one and continue executing and so here we are at eight zero one one and notice that you know
12:2612 minutes, 26 secondsjumps back to eat zero one one which is not actually the next instruction this is this is actually the last half of the address that we jump to so we're not
12:3312 minutes, 33 secondsquite at the next instruction which is the load a that's going to be an eight zero one two so if we keep going here we are at eight zero one two so again I think you know this is a little bit
12:4212 minutes, 42 secondsconfusing the way that this monitor shows what's going on because it prints out what's on the bus for each clock cycle even if that clock cycle is not actually transferring data on the bus
12:5012 minutes, 50 secondsbut nonetheless I think we can conclude that this is working correctly because now here we are at eight zero one two which is in fact the next load a and so
Chapter 7: Improving the program
12:5812 minutes, 58 secondswe should see that load a zero e which is the next LCD instruction that we want to execute and then we should again see another jump to subroutine to the LCD
13:0713 minutes, 7 secondswhich is going to be the eight zero six zero and so there it is reading the eight zero six zero and also pushing the return address which this time is eight
13:1513 minutes, 15 secondszero one six and the bottom line is if we let this run as we saw before it's just going to work because now we've got the RAM there and because we have the RAM we have a stack
13:2313 minutes, 23 secondsand because we have a stack or jump to subroutine instruction is going to work for us I think there are a few improvements that we can make to our
13:3113 minutes, 31 secondshello world program before we're completely done with this one of them you can probably see right off the bat here is that we're not clearing the screen at the beginning you know before
13:3913 minutes, 39 secondsit was working fine because when we first plugged the computer in the screen starts out cleared but here you know I let the program run for a little bit and we stop the clock and then I used the
13:4713 minutes, 47 secondsreset to reset it and as part of our reset sequence we don't actually clear the screen so let's go ahead and add that because that's a pretty straightforward thing to add well if we
Chapter 8: Assembling and testing
13:5513 minutes, 55 secondstake a look at the data sheet for the LCD module we can see there's an instruction for clearing the display and it's just all of the bits are zero except for the last bit which is a 1 and
14:0314 minutes, 3 secondsthat's fairly straightforward to do just go down here with all the other instructions that we're sending to the LCD and add another instruction to clear
14:1014 minutes, 10 secondsthe display and the instruction is just all zeros except for a 1 and that clears the display and once we load that instruction into the a register we just
14:1914 minutes, 19 secondsjump to the subroutine and that's it that should clear the display before we print our message so I'll save that and I'll switch over to the terminal and run
14:2714 minutes, 27 secondsour assembler to assemble that program into binary and this will output a file a dot out with the binary that we need to put on the EEPROM and we can take a
14:3614 minutes, 36 secondslook at what's on that binary if we want there's our program and it's now we need to do program that onto the EEPROM that's buried in here so what I'm gonna
14:4414 minutes, 44 secondsdo is disconnect all of this is I don't think I'm going to be using this monitor again in this video so I'll get that out
14:5314 minutes, 53 secondsof the way and then I can carefully remove the EEPROM carefully and put it
15:0215 minutes, 2 secondsin the EEPROM programmer being again careful to put it in the right place in the EEPROM Bergner and I'll go ahead and
15:1115 minutes, 11 secondswrite this to the pound and so it's writing that to the EEPROM and there we
15:2015 minutes, 20 secondsgo it's done let's pull the EEPROM out carefully put it back in our circuit there we go and now let's power this up
15:2915 minutes, 29 secondsyeah and we should get a hello world message
15:3315 minutes, 33 secondsreset hmm something's not working quite
15:4215 minutes, 42 secondsright here what's going on and it looks
15:5215 minutes, 52 secondslike my clock fell out how about that look that back in and there it goes
16:0016 minutesand we could speed this up and if i reset should clear and reprint it
16:0816 minutes, 8 secondsbeautiful and so there we go we've got working working RAM in our computer which means
Chapter 9: Future improvements
16:1616 minutes, 16 secondswe've got a working stack which means that our program that uses subroutines is working and as you can see it was easier easy to add another instruction
16:2516 minutes, 25 secondsat the LCD to get it to clear just by adding another subroutine call so that should make programming this thing a lot easier and in fact there are some more
16:3216 minutes, 32 secondsimprovements I want to make to the program for hello world so you know even six videos in I'm still not done with writing a basic hello world program but
16:4016 minutes, 40 secondsyou know what do you want for me I assume if you've been watching the last half-hour of timing diagrams you're probably okay with the situation but anyway in the next video I'm gonna add
16:4916 minutes, 49 secondssome more improvements to the program and also get rid of our clock module here and replace it with our one megahertz crystal oscillator clock so
16:5816 minutes, 58 secondsthat our computer will actually be running at the speeds that we talked about when we looked at the timing diagrams and so there'll be a few more interesting things that we'll have to think about when we do that and remember
17:0617 minutes, 6 secondsif you're interested in following along with these videos you can get all the parts I'm using over at my website Eater dotnet slash 6502 I've got the base
17:1417 minutes, 14 secondscomputer kit as well as everything else you need to follow along with these videos so you can check that out at either net slash 6502 and of course as
17:2217 minutes, 22 secondsalways I want to thank all my patrons your support is a huge part of what makes these videos possible so thank you