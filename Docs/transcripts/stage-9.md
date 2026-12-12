Chapter 1: LCD timing issue
0:000 secondsI've been building this little computer based on the 6502 processor and we had it successfully printing out hello world but that was with this really slow clock module and so in the
0:088 secondslast video I replaced that with a one megahertz oscillator like this but when I did that it doesn't work anymore we
0:1616 secondsreset this doesn't display the message and I know a number of you who are following along with these videos maybe you got the kit from my website so you have all the parts I know a number of
0:2525 secondsyou were having the same issue and I teased a bit at the end of the last video that this is because the LCD takes a little bit of time to execute each instruction and one megahertz the
0:3333 secondsprocessor is just going too fast so let's see what we can do about that well what's happening is you know we initially power up the computer and
Chapter 2: Analyzing LCD speed
0:4040 secondsinitially you can see the LCD is not initialized it defaults to this one line mode that looks like this but when we
0:4848 secondsreset the processor so it starts running our code we see that the LCD appears to get initialized or at least it goes into this two line mode and the cursor shows
0:5656 secondsup but nothing else happens and I think that's because the very first instruction we send to the LCD is this initialization instruction that sets the
1:031 minute, 3 secondsinterface into 8-bit mode set to two display and selects the right font but once our code sends this instruction it takes the LCD a bit of time to actually
1:121 minute, 12 secondsdo the instruction you know but our code just keeps going and sending all these other instructions before the LCD is ready and in fact I think we're sending
1:191 minute, 19 secondsall these instructions and the entire hello world message while the LCD is still processing you know this first instruction up here now if we look at
1:271 minute, 27 secondsthe data sheet for the LCD module you can see it warns us about this and it says when an instruction is being executed for internal operation no other instruction other than busy flag address
1:361 minute, 36 secondsread instruction can be executed so once we execute this first instruction here the LCD isn't going to do anything else while it's busy and so you might think
1:451 minute, 45 secondswell wait a minute that you know the cursor is showing up on the screen so doesn't that mean that the next instruction that turns the cursor on is running and honestly you know I'm not
1:521 minute, 52 secondssure maybe you know it might it might also just be that the cursor is on by default yeah if you look at the data sheet you can see it says each of these instructions that we're doing takes 37
2:012 minutes, 1 secondmicroseconds to execute and at 1 megahertz you know 37 microseconds is going to is going to be 37 clock cycles if you look at what we're doing to
2:092 minutes, 9 secondsexecute each of these instructions you know we're loading something into the a register and then we're jumping down to this seedy instruction subroutine which is down here and this sets all the right
2:172 minutes, 17 secondscontrol bits or whatever it is to send the instruction well all of this code you know if we if you look up you know the instruction cycle times for each instruction it turns out all of this
2:252 minutes, 25 secondscode takes about 35 clock cycles and so that means it ought to take about 35 microseconds so we're going to fast but maybe only barely
Chapter 3: Initial attempts at fix
2:332 minutes, 33 secondsnow one trick yeah if you want to add just a short delay is is to put some no op instructions in here now each no op
2:402 minutes, 40 secondsinstruction takes two clock cycles so you know if we've got five no ops or actually go ahead and put ten no ops in here that ought to add about 20
2:482 minutes, 48 secondsmicroseconds of delay so let's see if this works I'll save this and run the
2:532 minutes, 53 secondsassembler I'll get the EEPROM out of the
3:023 minutes, 2 secondscircuit and put it into the programmer and then I'll reprogram the EEPROM and there it goes I'll just speed this up and there it is
3:113 minutes, 11 secondsit's done it's now where you put the EEPROM back in the circuit and power it back up reset it again make sure it runs
3:193 minutes, 19 secondsthe program and it looks like the same thing so what's going on so now these no
3:273 minutes, 27 secondsops the the entire process of sending an instruction should now be taking about 55 clock cycles because you know I figured out that it was 35 clock cycles
3:343 minutes, 34 secondsjust to execute the code that we had plus we added these ten no ops so that should add another 20 clock cycles so so
3:423 minutes, 42 secondsthe whole thing is 55 clock cycles which at one megahertz would be 55 microseconds and I would think that if the execution time of each instruction
3:483 minutes, 48 secondsis only 37 microseconds it's oughta work but but I don't know maybe we need a little bit more delay and of course we can add more delay by adding more no op
3:563 minutes, 56 secondsinstructions each instruction gives us another two microseconds so we could go to 20 no ops and that'll take 40 microseconds which hopefully will be
4:054 minutes, 5 secondsenough because that means we do all the stuff we need to do to send an instruction then do nothing for 40 microseconds remember the datasheet says each instruction takes 37 microseconds
4:144 minutes, 14 secondsto execute so we do nothing for 40 microseconds and then we begin to set up for the next instruction so let's try this out I'll get the EEPROM in here and
4:224 minutes, 22 secondsreconnect power and hit reset to start the program and that still didn't work so you know
4:294 minutes, 29 secondsin principle there should be some amount of delay we can have that we'll make this work right because we had it working with this slower clock and you know of course this was like five orders
4:374 minutes, 37 secondsof magnitude slower but still at least in principle adding some delay somewhere oughta fix this well I won't bore you with the whole thing but I kept adding
Chapter 4: Understanding busy flag
4:454 minutes, 45 secondsno ops and kept adding no ops until I finally got it working and it took a lot more than I expected apparently seven hundred no out still
4:524 minutes, 52 secondswasn't good enough but 750 did the trick you can see if I power it up and hit reset there we go now why I would need
5:015 minutes, 1 second750 no ops or you know 1500 microsecond delay it is not entirely clear so one thing I noticed in the datasheet is this
5:095 minutes, 9 secondsnote that says you know to be sure that it's not in the busy state before sending an instruction also says that if an instruction is sent without checking the busy flag the time between the first
5:175 minutes, 17 secondsinstruction and next instruction will take much longer than the instruction time itself so it says yeah the instruction times are in table 6 here so these are the the how much time it takes
5:255 minutes, 25 secondsto execute each instruction but if you don't check the busy flag then it might take much longer than that and I don't know that seems weird to me you know why
5:335 minutes, 33 secondswould not checking the busy flag make it take longer so it seems kind of strange and the other thing I noticed is that 750 no ops will give us a 1500
5:415 minutes, 41 secondsmicrosecond delay and 1500 microseconds is 1.5 milliseconds and so this return home instruction jumped out to me as
5:485 minutes, 48 secondstaking about 1.5 milliseconds but you know we're not using that instruction anywhere in our program so initially I didn't I didn't think anything of that
5:565 minutes, 56 secondsyou know we're doing function set which is 37 microseconds display on-off control which is 37 microseconds entry
6:036 minutes, 3 secondsmode set which is 37 microseconds and clear display which is suspiciously missing an execution time so so maybe
6:116 minutes, 11 secondsthis one this clear display is actually taking you know fifteen hundred microseconds you know who knows but whatever's going on you know one thing's for sure
6:186 minutes, 18 secondsnobody wants a program with 750 no op instructions in a row like this there's got to be a better way and of course the better way is to do what the data she
Chapter 5: Writing busy flag code
6:266 minutes, 26 secondstells us we should do we should check the busy flag and wait until the LCD isn't busy before sending it the next instruction so how does that work well one of the instructions here is to read
6:346 minutes, 34 secondsthe busy flag and address down here at the bottom and like all the other instructions the register select is to indicate that its instruction but the
6:426 minutes, 42 secondsreadwrite bit is set to one because we're reading you know we're not sending an instruction to the LCD like all these other things so we're actually reading data from the from the LCD and when we
6:516 minutes, 51 secondsread we're gonna get an 8-bit value and that's that's what this is here and seven bits are this sort of address counter thing but the top bit is the
7:017 minutes, 1 secondbusy flag and that's what we're looking for so let's write some assembly code to read that now so first things first let me get rid of all these no op instructions highlight these and jump
7:107 minutes, 10 secondsdown to the bottom of this block here and I'll just get rid of all that so there we are 750 fewer lines all right so to read the busy flag maybe I'll make
7:187 minutes, 18 secondsanother subroutine I'll call it LCD wait and then we can call this subroutine and it'll just wait until the LCD isn't busy and then in the return and so to read
7:277 minutes, 27 secondsthe busy flag we need to set register select to zero and the readwrite flag to one so I'll load that into the a register just the readwrite bit is set
7:357 minutes, 35 secondsand I have these symbols defined up here at the very top go all the way up here so the readwrite flag is I've got a simple set for that so back down where I
7:437 minutes, 43 secondswas I can just say RW 2 to get just the right bit set so that's in the a register and then if we do a store a port a that'll put that value out on
7:527 minutes, 52 secondsport a of the 6 5 to 2 interface adapter and port a is these first 8 bits on the left which I've really only got 3 bits
8:008 minuteshooked up for the register select read/write and enable bits anyway this will set those bits so that we're ready to do this read operation and then like any of the other instructions here that
8:098 minutes, 9 secondswe've been doing to actually perform the operation we have to toggle the enable bit hi so a load a and I want to keep everything else the same so I still want
8:168 minutes, 16 secondsthe read right fit set but then I also want the enable bit set so I'll just or those together so both bits are set and with that in the a register we can put
8:238 minutes, 23 secondsthat out on port a of the 65 22 by doing a store a for day again and now that toggles they name a bit high to actually
8:308 minutes, 30 secondsdo the read so now the LCD will be outputting whether the busy flag is set or not along with this address counter thing and that'll be output on the 8
8:398 minutes, 39 secondsdata bits which are hooked up to port B of the 65 22 here so we go back to our code we can load a from port B and
8:468 minutes, 46 secondsthat'll read from port B which is hooked up to those data bits and put the contents into the a register except for one problem actually every else we've been writing to port B so you
8:558 minutes, 55 secondsknow we're here restoring a to port B and down here where we're printing character restoring a to port B so everywhere else we're writing to port B
9:039 minutes, 3 secondsbecause we're writing information to the LCD we're not you know this the first time we're actually reading something from it and to do that at the top of our program we had to set all of the pins on
9:129 minutes, 12 secondsport B to be output pins by by writing ones to the data Direction register for port B well now that we want to read
9:209 minutes, 20 secondsfrom port B we want to sort of turn that around at least temporarily down here in our our new subroutine so come back down
9:289 minutes, 28 secondshere and before you do any of this stuff I want to set the direction of Port B to input so I want to write all zeros to the data Direction register for Port B's
9:359 minutes, 35 secondsthat'll set that as input and it will write that to DDR B and that's the data Direction register and DDR B is just an address you know it's defined up here at
9:449 minutes, 44 secondsthe very top as six zero zero two and in a previous video we hooked up this interface adapter chip so it's enabled for those six zero zero whatever
9:529 minutes, 52 secondsaddresses so this will set port B as input down here and then you know we can just copy this and at the end of
10:0010 minuteswhatever it is we're doing here we can set it back to being output again so so I'll just add that down here okay so
10:0910 minutes, 9 secondswe're setting port B to input then we are telling the LCD we want to read the busy flag and then we're toggling the enable flag on to actually execute that
10:1810 minutes, 18 secondsread and then we're reading the the result from Port B into the a register so once we do that we've got the busy flag in the a register and we just want
10:2610 minutes, 26 secondsto check if it's set and if it is we want to loop back up up to the I guess up to here and just sort of keep going through this loop of all this stuff and
10:3510 minutes, 35 secondsjust keep reading it until it isn't busy anymore so how do we do that well we're gonna need some kind of conditional jump or branch instruction or something that
Chapter 6: CPU flags and branching
10:4310 minutes, 43 secondswill that will loop back up to the the top of our subroutine if the busy flag is set but then you know continue executing something and maybe return
10:5010 minutes, 50 secondsfrom the subroutine down here at the bottom if it's not set and the 6502 gives us a bunch of conditional jump
10:5710 minutes, 57 secondsinstructions which are all these branch instructions here you can see there's a you know branch on carry clear branch on carry set branch if equal branch if
11:0611 minutes, 6 secondsresult - not equal plus branch on overflow clear overflow set there's a lot of different conditional branching instructions but what do they all mean and which one can
11:1511 minutes, 15 secondswe use to branch to one part of the code if the busy flag is set from the LCD and a different part of the code if the busy flag isn't set well the key to understanding these different
11:2211 minutes, 22 secondsinstructions is that they all work off of different CPU flags so the internally in this in the 6502
11:2911 minutes, 29 secondsthere's a processor status register that stores eight bits of status and some of these you know reflect different modes that the processor might be in but
11:3811 minutes, 38 secondsrelevant to what we're doing there are a few bits that are updated by certain instructions so the carry flag the zero
11:4511 minutes, 45 secondsflag the overflow flag and the negative flag are all potentially updated by different instructions and if we go look at the different instructions show a
11:5311 minutes, 53 secondsdifferent table here somewhere there's this column out here that shows what processor status Flags register flags are updated so for example this add with
12:0212 minutes, 2 secondscarry instruction here the the first instruction add with carry will update the negative flag the overflow flag the zero flag and the carry flag so anytime
12:1012 minutes, 10 secondsyou do in addition with this instruction all of these flags are going to be updated based on the result of that addition like you know if you're trying to add two numbers and the result is
12:1912 minutes, 19 secondsmore than 255 the answer is not going to fit in 8 bits but the processor could set the carry flag for example to to indicate that and then you can use a
12:2712 minutes, 27 secondsbranch of carry said or a branch of carry clear instruction to do something differently in each case now one instruction that turns out to be really
12:3512 minutes, 35 secondsuseful here is the compare instruction and what it does is basically subtract something from the a register and then ignores the results so it doesn't change
12:4312 minutes, 43 secondswhat's in the a register but it does update the status register as if it had done that subtraction so let me give you an example you know if we did compare
12:5212 minutes, 52 secondsforty two this would compare whatever is in the a register to forty two but really what it does is it subtracts 42
13:0013 minutesfrom whatever's in the a register and doesn't do anything with the result but it will set the status register as if it had so if the a register had 42 in it
13:0913 minutes, 9 secondslike if we did a load a 42 beforehand then this is gonna be the same thing well this compare 42 is gonna subtract
13:1613 minutes, 16 seconds42 from 42 which is 0 and it doesn't put the 0 anywhere but what it does do it sets the zero flag so the zero flag
13:2413 minutes, 24 secondswould be equal to one after this compare but then there's this branch if equal where is it there we go which will jump
13:3113 minutes, 31 secondsif the zero flag is set to one so if the zero flag is set then it will jump and you can see why it's called branch if equal because you know this will compare
13:3913 minutes, 39 secondsthe a register to forty two and then jump if the a register equals forty two right so if we said branch if equal to
13:4913 minutes, 49 secondsyou know some address then it's going to it's going to branch to that address if they register equals forty two because we would subtract 42 from forty two we
13:5613 minutes, 56 secondsdon't do anything with the result we set the zero flag but then this branch if equal instruction looks at that zero flag azusa that's set I better branch to that instruction instead of continuing
14:0514 minutes, 5 secondsexecution so the name sort of makes sense branch if equal after we compare something but it's useful to know that the way it really works is by simulating
14:1214 minutes, 12 secondssubtraction and then branching if that zero flag is set but anyway back to what we're trying to do you know we've read this busy flag into the the a register
Chapter 7: Implementing the logic
14:2014 minutes, 20 secondsand then we want to figure out if it's set now we can't just check if the a register is zero or not because only this one bit is the busy flag the rest
14:2814 minutes, 28 secondsof these bits are you know the address counter and you know who knows what what they're gonna be and we don't really care so what we can do is use the the
14:3514 minutes, 35 secondsend instruction to do a bitwise and with with the one bit that we actually care about so for example if we read this into the a register and we get you know
14:4314 minutes, 43 secondsthis you know whatever binary thing you know the busy flag is set but we don't care about all this other stuff we could end that with one zero zero zero zero
14:5114 minutes, 51 secondszero zero zero and then the result would just be the logical and of each bit so if this bit and this bit are set then you know the result is going to have to
14:5914 minutes, 59 secondshave that set but for every other bit since these are all zeros you would never have a situation where you know this bit and this bitter set because this bit will never be set so basically
15:0715 minutes, 7 secondszeroing out all these bits except for the top bit which is the busy flag so by anding with this value or basically zeroing out all of the bits
15:1515 minutes, 15 secondsexcept the top bit which is the busy flag which means that after this now the entire value will either be zero if the busy flag isn't set or not zero if it is
15:2315 minutes, 23 secondsand just a double check we can see that the end instruction does in fact update the zero flag so we could use that to conditionally jump to stay in a loop
15:3215 minutes, 32 secondsuntil the busy flag isn't set anymore so let's do that so here after we've read the busy flag we're anding it with with one zero zero
15:4015 minutes, 40 secondszero just to pick out that top bit to zero out all the other bits and and then this will this and will also set the processor is a status zero flag
15:4815 minutes, 48 secondsdepending on whether the LCD is busy flag is set or not sometimes we can do a branch if equal because branch if equal is going to look at that zero flag and
15:5515 minutes, 55 secondswe can jump back up to LCD wait although wait a minute is this right let's think this through so we want to stay in the loop while the LCD is busy
16:0216 minutes, 2 secondsso if the LCD is busy then anding like this to pick out the busy flag will be nonzero so LCD busy flag a set then that
16:1016 minutes, 10 secondsmeans the cpu zero flag will not be set so we want to stay in the loop while the LCD is busy so that means we want to
16:1716 minutes, 17 secondsstay in the loop while the zero flag is not set so really we want branch if not equal since that'll branch if the zero
16:2416 minutes, 24 secondsflag is not set so there we go and I don't know I find this a little bit confusing because the end here is picking out this this bit that we we
16:3216 minutes, 32 secondscare about but then the branch if not equal really means we're branching if this bit is set right so maybe in this
16:3916 minutes, 39 secondscase maybe it makes more sense to think about this as branch if not zero but anyway this ought to stay in that loop or I guess sort of create this loop
16:4616 minutes, 46 secondsthat'll just keep looping until we read the busy flag and it's not set once that happens then we you know just need to
16:5416 minutes, 54 secondssort of clean up down here we're already setting port B back to output but we should also clear the enable bit so I can do that by just copying this down
17:0217 minutes, 2 secondshere since that will turn off the enable bit and so now this ought to ensure that everything's cleaned up before we return from the subroutine so now we should be
17:1117 minutes, 11 secondsable to use this in our LCD instruction subroutine and this is the subroutine that sends an instruction to the LCD module that we did in previous video so
Chapter 8: Testing the fix
17:1917 minutes, 19 secondsbefore we send the instruction we could just do a jump to subroutine LCD wait and this will you know then go up to our
17:2617 minutes, 26 secondsLCD weight routine and wait until the busy flag isn't set before continuing with the rest of whatever it does to actually send an instruction the one
17:3417 minutes, 34 secondsthing to be aware of is that the LCD weight subroutine we we just wrote uses the a register right you know we're loading things into the a register here
17:4217 minutes, 42 secondswhere we're reading we're reading that busy flag into the a register so this is actually gonna be a problem because the LCD instruction
17:5017 minutes, 50 secondssubroutine sends an instruction to the LCD but the way it works is the instruction it sends is whatever was put in the a register before calling us up here we put something in the a register
17:5817 minutes, 58 secondswe call LCD instruction that jumps down here to LCD instruction and we actually
18:0618 minutes, 6 secondsdepend on having that thing in the a register in order to send it as an instruction well if I'll see the instruction immediately calls LCD wait
18:1618 minutes, 16 secondsan LCD wait clobbers what we had in the a register then that's going to be a problem so what we can do is in our LCD wait subroutine here we can just push
18:2418 minutes, 24 secondsthe value from the a register onto the stack of the beginning and then pull off the stack into the a register at the end that way that a register will be back the way we found it since we have to be
18:3218 minutes, 32 secondscareful here in our loop that we don't jump all the way back up to the top here and push something else onto the onto the stack you know we only want to push one thing onto the stack of the
18:4118 minutes, 41 secondsbeginning of the subroutine and then and then pull it off at the end so maybe I need to add another label here it's like
18:4718 minutes, 47 secondsLCD busy and then here we'll jump to LCD busy and in fact I can even move this
18:5618 minutes, 56 secondsdown a bit because there's no reason to keep setting port B to input you know we only need to do that once at the beginning and then you know we're setting it back to output here at the
19:0519 minutes, 5 secondsend so this ought to work I think we push the a register onto the stack we set port B as input then we you
19:1319 minutes, 13 secondsknow do all this stuff to read from Port B we check if the busy flag is set and if it is we loop back up to LCD busy
19:2019 minutes, 20 secondshere and and just keep checking and then once it's not set when you stop reading from the LCD and set port B back to
19:2719 minutes, 27 secondsoutput pull the original value in the original register and then returned from the subroutine and so we're calling that
19:3619 minutes, 36 secondssubroutine right here before we send an instruction to the LCD and maybe we should also do it before we print the character to the LCD so anytime we're
19:4519 minutes, 45 secondsdoing anything with the LCD we check to see that it's busy or we wait I guess until it's not busy before sending it you know either an instruction or sending it a character so let's try this
19:5419 minutes, 54 secondsout I'll save it run the assembler again get the EPROM back into the programmer I'm the assembler there it goes it's
20:0320 minutes, 3 secondsprogramming and I'll let this speed this up a little bit and it's done so now let's put this EEPROM in get that one
20:1120 minutes, 11 secondsout this is the one with the new program put that in and then I'll power this up
20:2020 minutes, 20 secondsreset and there it goes it's working so that's awesome now at this point I'm actually curious if this is faster or better in some way
Chapter 9: Timing comparison
20:2920 minutes, 29 secondsthan what we had before with the 750 no ops I mean obviously aside from the ridiculousness of the code with 750 lines of no op so I have that program
20:3720 minutes, 37 secondswith all the no ops on this other EEPROM here and of course I have the program that we that we just wrote here that checks the busy flag on this EEPROM here
20:4420 minutes, 44 secondsso we can sort of compare them so I put this other one back in there real quick power this up and of course this one
20:5420 minutes, 54 secondsworks too this is the one with all the no ops and I think what we can do to kind of see how fast it's running is take a look at the enable pin on the LCD because for each instruction or
21:0221 minutes, 2 secondscharacter or whatever we're sending to the LCD we're toggling that enable pin so if we look at it we ought to be able to see sort of the timing of everything
21:0921 minutes, 9 secondsit looks like I may be bounced the enable pin a couple times got a couple X exclamation points cuz that I guess was the last data that was on there but
21:1721 minutes, 17 secondsanyway well reset this and so now this is set up to look at that enable pin and so I'll set the oscilloscope here to a single shot and trigger here somewhere
21:2521 minutes, 25 secondsso it should start capturing once the enabled pin goes high so let me hit reset and run the program and there we go you can see you can actually see the
21:3321 minutes, 33 secondsfour instructions that we're sending with the 1500 millisecond or so delay between each one actually I guess it's a little bit longer than fifteen hundred milliseconds because the no ops are
21:4221 minutes, 42 secondsadding 1,500 milliseconds but the you know actually sending the instruction itself is another load we figure like 35 microseconds and then I guess this stuff
21:5021 minutes, 50 secondsout here I'm actually zoom in here I can see our instructions and then if we go all the way over here this is probably the message itself that looks like it
21:5921 minutes, 59 secondsshould match the 13 characters that we send to print our hello world message it's okay let's compare now the the new program that checks the busy flag so
22:0722 minutes, 7 secondsI'll just connect power here get this EEPROM out of here put the other one in power back up reset yep that's still
22:1722 minutes, 17 secondsworking but now let's retry the scope here so I'm out of here go back to single-shot mode and then I'll reset the computer again so it reruns the program
22:2622 minutes, 26 secondsand look at that definitely it takes less time overall to run I haven't changed the scale here but let's uh you know actually zoom in there and take a look at what's going on so I'm just
22:3322 minutes, 33 secondsguessing here but it looks like we've got our function set and then or actually we check the busy flag and then function set then check the busy flag
22:4122 minutes, 41 secondsand then this would be display on check the busy flag and then what was it set the increment mode and then display on
22:4922 minutes, 49 secondsand clear the screen and then it looks like it's probably just continually checking the busy flag so so I guess it's that that clear displaying
22:5722 minutes, 57 secondsinstruction here that takes forever because then it's you know checking the busy flag checking the busy flag and so on until it gets here and then and then here it looks like it's probably just
23:0523 minutes, 5 secondssending the message because that's the next thing I would do and that's you know checking the busy flag between each character so I guess I guess it really
23:1223 minutes, 12 secondswas the clear display instruction you know because we've got you know one two three four instructions and and it's
Chapter 10: Printing with loops
23:2023 minutes, 20 secondsthat fourth instruction that then we get stuck in this are not stuck but we're in this loop for a while where we're checking the busy flag before we can print the message so i yeah that's I
23:2823 minutes, 28 secondsdon't know I don't know about you I think that's pretty cool to see we've got our hello world program working again and this seems like the right way to do it really the only other thing we
23:3623 minutes, 36 secondscould do to improve this is we go back to the code this part where we actually print the message uh-hum it's kind of annoying to have each character
23:4523 minutes, 45 secondsindividually sent like this and it would be a lot better if we just had a loop that printed out the whole message and the way to do that is you know right now we're loading each character into the a
23:5323 minutes, 53 secondsregister directly and calling print care to send it to the LCD but instead of using this load of media syntax with the hash sign here to load a character we
24:0224 minutes, 2 secondscould have the character somewhere else in memory and load it from there so for example somewhere else in memory say you know down here I can add a label
24:0924 minutes, 9 secondsso we'll call it message and then just put a byte which I can still represent as a character like this and then instead of directly loading an H into
24:1724 minutes, 17 secondsthe a register like we're doing up here I can do load a message and that will
24:2424 minutes, 24 secondsload a byte from the address referred to by the label message down here so that's gonna load this H down here and of course you know that that's
24:3324 minutes, 33 secondsnot much better but the other thing I can do is instead of just having a single bite down here is I can actually have a whole string so if I change this
24:4024 minutes, 40 secondsinstead of bite to a skeezy I can put the the whole message down here and what this does is it says at this point in memory you know referred to by this
24:4924 minutes, 49 secondslabel message sort of after this jumped loop instruction and before the you know the LCD weight and just gonna put this
24:5724 minutes, 57 secondsstring right there in our in our binary output and it's just going to insert this string and the Z in ASCII Z means
25:0525 minutes, 5 secondsthat not only we have the string in memory but at the end of the string there'll be an extra byte that's just a 0 so actually you know let me save this
25:1225 minutes, 12 secondsand assemble it real quick I'll run the assembler again and then do a hex dump of the output to see what's in the assembled binary file and here you can
25:2025 minutes, 20 secondssee the message helloworld is is right in there and at the end of the message this byte here so this would be the the LD exclamation point you can see there
25:2925 minutes, 29 secondsis a 0 null byte and then after that we have the four eight eight nine zero zero which actually corresponds to the push a
25:3725 minutes, 37 secondsand then load a zero zero which is just the the code that comes that comes after this so this message is here and then there's just you know push a load a zero
25:4425 minutes, 44 secondsso it's just kind of jammed right in the middle of this code but that's fine you know because we have a jump here and then this is the beginning of a subroutine so this isn't really in in
25:5225 minutes, 52 secondsanyone's way but we have this this message here in it it's gonna be in our ROM it's gonna be at an address that we can refer to by this label message but
26:0126 minutes, 1 secondanyway you know up here we've got this thing where we're loading a message and of course this is still only good just gonna load H into the a register because a register is only one byte so just
26:1026 minutes, 10 secondsgonna load that first bite but then what we want to do is you know print that character and then somehow load the next byte so you know I just want that like
26:1826 minutes, 18 secondsso the address of message plus one or something like that and then this would be you know the address have message plus 2 and and so on we could do
26:2626 minutes, 26 secondssomething like that unfortunately this doesn't work written quite like this but there is a way to do it with the X register which is sort of the the index register so if I say load a message
26:3526 minutes, 35 secondscomma X that means use the address of message as because messenger member is pointing to some place in in ROM which has this
26:4426 minutes, 44 secondsmessage so use use the address of that and then add whatever's in the X register so if we set the X to 0 up here
26:5126 minutes, 51 secondsby doing load X 0 then if we add X here you know X is 0 this is going to be the same thing so we're just loading message
26:5726 minutes, 57 secondsbut then if we do in increment X and then load a message comma X here then
27:0427 minutes, 4 secondsthis is going to load message + 1 because X started as 0 we incremented it to 1 here and we could sort of keep doing that right so
27:1227 minutes, 12 secondsincrement X again load a message comma X this is now going to be you know message
27:1927 minutes, 19 secondsplus 2 right because if X start to 0 we incremented it to 1 incremented 2 and we could keep going but now we've actually got something that's a bit easier to make a loop out of because we're doing
27:2827 minutes, 28 secondsthe same instructions over and over again so what we want to do is we want to load the current character of the message into the a register you know call the subroutine to print that
27:3727 minutes, 37 secondscharacter increment X and then jump back up sort of to the top of this block to print the next character so I can just
27:4427 minutes, 44 secondssay jump print or something and then put a label here call it print and then this will you know sort of start with the
27:5227 minutes, 52 secondsfirst character in our message print that increment it and then jump back up here and and print the next character and so on and that means I can get rid
28:0028 minutesof all of this other stuff that we were using to print hello world you know character by character like that get rid of all that so now we have
28:0728 minutes, 7 secondsour message down here hello world and we have this little block of code here that will sort of loop character by character and print them all out the only problem
28:1428 minutes, 14 secondsis it won't actually ever stop because this just always increments X and it always jumps back up to print and so it'll start printing hello world to the
28:2228 minutes, 22 secondsLCD but then it's going to keep going past that 0 and into you know this code here it's actually going to be printing sort of whatever character
28:3028 minutes, 30 secondsrepresentation it can come up with for for this code to the LCD which you know I don't know it might look kind of interesting but it's not what we want so in order to stop printing when we get to
Chapter 11: Final hello world
28:3828 minutes, 38 secondsthe end of our message we can take advantage of the fact that this ask easy thing is putting a null or a 0 byte at the end of the message so here after we
28:4628 minutes, 46 secondsload a from from the message plus the X offset to get the next character the message it turns out that the load a command will set the zero flag if what
28:5428 minutes, 54 secondsit loaded was a zero and that's great because the branch if equal instruction will branch only when the zero flag is
29:0029 minutesset so we could just say branch equal to loop which will just sort of branch
29:0829 minutes, 8 secondsright down here to this loop after you know after we're done printing so if we just loaded a zero meaning we got to the end of our message then jump out of our
29:1529 minutes, 15 secondsyou know our print loop here down to just our little infinite loop that we kind of run when we get to the end of our program so I think this ought to
29:2329 minutes, 23 secondswork you know we initialize the X register to zero and then we go through this loop where we're incrementing X and you know printing each character in our message until we load a null byte which
29:3129 minutes, 31 secondstells us we got to the end of the message so let's try it out save this and again run the assembler disconnect
29:3829 minutes, 38 secondspower and get the EEPROM back in the programmer then this will run the programmer so there we go we're programming that on to the EEPROM and
29:4629 minutes, 46 secondsnow let's see if this works and like that powers right up hello world there it is
29:5629 minutes, 56 secondsnine videos into this adventure and I think we finally have a whole world program that I'm happy with and now it's pretty easy to make it say something else so you just come in here and edit
30:0530 minutes, 5 secondsthis message to say whatever we want and the thing about the LCD module it's got two lines and the way it works is that each line you know is 16 characters
30:1230 minutes, 12 secondslong but internally each line is represented as 40 characters so if you send it something that's longer than 40 characters character number 41 will show
30:2130 minutes, 21 secondsup on the second line so here in my editor let's see my string starts at column you know 19 it's saying so if I
30:2830 minutes, 28 secondsgo out to column 59 that'll be 40 characters into the string so I can add some more text that will appear on the
30:3630 minutes, 36 secondssecond line of the display so let's try that I'll save this and reassemble and
30:4330 minutes, 43 secondsreprogram the EEPROM so let's put the EEPROM back in and we'll power it up reset and there we go so at this point
30:5230 minutes, 52 secondsI'm going to officially say I'm done with this HelloWorld program though there are definitely at least a couple more things I want to do with the 6502
31:0031 minutescomputer in future videos so if that interests you I'm sure you can figure out how to tell you tube to tell you when I release a new video and you can still get kids
31:0731 minutes, 7 secondswith parts for any of these projects over at my website you know we've got all the parts in stock and we're still able to ship but because of the shutdowns right now everything's taking
31:1531 minutes, 15 secondsjust a little bit longer maybe even be a week or so right now but check eater net slash shop for the latest on that and as always thanks to all my patrons your
31:2331 minutes, 23 secondssupport is a big part of what enables me to make these videos so thank you