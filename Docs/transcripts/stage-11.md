Chapter 1: Introduction to interrupts
0:000 secondsnormally a cpu executes instructions in order when the cpu first powers up and resets there's some particular address it goes to it starts fetching and executing instructions
0:088 secondsand maybe there's loops and jumps and things but you know it's basically just executing those instructions but most cpus also support interrupts
0:1616 secondsand what that does is when an interrupt occurs the cpu will stop in the middle of whatever it's doing and go execute some other code somewhere else before picking up where
0:2424 secondsit left off in this video i'll show you how hardware interrupts actually work on the 6502 processor and apologies for the interruption but
0:3232 secondsif you want to follow along with these videos you can get a kit with all the parts for this little breadboard 6502 computer over at my website eater.net
0:4040 seconds6502 but anyway for an interrupt to work we need two things one is we need some way of triggering the interrupt and then we need some code that runs
0:4747 secondsonce the interrupt is triggered so for triggering the interrupt the 6502's got two ways of doing it there's pin 4 which is interrupt request and pin
0:5555 seconds6 which is non-maskable interrupt you can see we've got both of those tied to five volts right now and they're they're active low that's what the b means and so the interrupts are
Chapter 2: IRQ and NMI signals
1:041 minute, 4 secondstriggered by uh by pulling either of these pins low and there's there's two different types there's two types of interrupts they work a little bit differently and i'll go into some of the differences
1:121 minute, 12 secondsthere here in a minute but the other piece we need is once that interrupts triggered either way we need some code that runs and the way that works is actually similar to the
1:201 minute, 20 secondsway that the processor runs code when it first starts up or when we reset it which is if you remember back you know the very first video where i started
1:281 minute, 28 secondsactually running instructions on this processor here which you can check out right there we had to configure this reset vector
1:361 minute, 36 secondsso at address ffc and fffd in the rom we've got the address of the first bit of code to start executing
1:441 minute, 44 secondsand that's the the reset vector so when the processor first resets after power on it goes there and it starts executing code well we've got these other two vectors
1:521 minute, 52 secondsfor nmi non-maskable interrupt at ffa and for interrupt request irq at fffe so we can actually set up addresses at
2:012 minutes, 1 secondthose two locations to tell the processor what code we want to execute when we get those types of interrupts so see what that looks like
Chapter 3: Setting up interrupt vectors
2:092 minutes, 9 secondsif we actually look at any of the the code that i've done for this um if we go all the way to the bottom of that code you'll see this spot here where we have you know address fffc
2:172 minutes, 17 secondsand then we have a word at that address which is this well it's a label reset but reset corresponds to the address of the reset label
2:252 minutes, 25 secondswhich if we go back up to the top here you can see the reset label here is at the top and this is where when the processor starts up and resets
2:332 minutes, 33 secondsthis is the code it starts executing um so this is resetting and initializing the display and then you know goes on to to whatever whatever else this program does
2:422 minutes, 42 secondsbut if we go back down to the bottom we can add in addresses for the nmi or the irq as well so instead of saying fffc we can say
2:502 minutes, 50 secondsfffa and then at address f a that's the address for the nmi vector
2:562 minutes, 56 secondsright address fffa is for nmi and then fffc so well a and b is nmi because it's a it's two bytes
3:053 minutes, 5 secondsand then fffc and d is the reset and then enf is going to be for the irq so we have the nmi we have the reset and then we
3:123 minutes, 12 secondscan have the irq here and so these are our new labels that aren't defined anywhere but i can define them here so i can say
3:203 minutes, 20 secondsnmi is a label and i can say irq is a label and so now we kind of filled out this entire table if you will of the
Chapter 4: Writing the interrupt handler
3:283 minutes, 28 secondsvector locations we've got the irq we've got the reset and we've got the non-maskable interrupt so now on one of these types of interrupts whether it's the nmi type
3:353 minutes, 35 secondsinterrupt or the irq type interrupt when either of those occurs the processor can can stop what it's doing or be interrupted from what it's doing if you will
3:423 minutes, 42 secondsand start executing code up uh you know at this label then there's a special instruction rti which is return from interrupt
3:503 minutes, 50 secondsthat will tell the processor okay we're done with this interrupt routine go back and continue where you left off so we
3:573 minutes, 57 secondscan do that for the nmi we can do that for the irq as well and so with this we have the the sort of interrupt handlers for either of these types of interrupts so if
4:054 minutes, 5 secondsif either of those pins go goes low and triggers an interrupt we'll execute this code it's not really a lot of code yet but we could we could
4:134 minutes, 13 secondsput more in here we could write some more code in here to actually execute but first you know to trigger the interrupt let's actually hook this up so that we can um we can cause an interrupt to happen
Chapter 5: Hardware implementation
4:214 minutes, 21 secondsbecause right now this is just tied high so we're never going to get an interrupt but what we can do is we can get rid of that and instead of so pin 4 is
4:304 minutes, 30 secondspin 4 is the irq pin interrupt request so let's pull that out so that's no longer tied to 5 volts and instead what
4:384 minutes, 38 secondswe'll do is we'll add a button down here somewhere that we can use to control what that is so we'll hook that pin
4:464 minutes, 46 seconds4 up to our button and then i'll connect that same pin through a resistor this is just a 1k
4:544 minutes, 54 secondsresistor but anything sort of you know in that range will be fine uh we'll connect that to 5 volts and so at this point you know
5:025 minutes, 2 secondswe're still connected from 5 volts through a resistor of course into pin 4.
5:075 minutes, 7 secondsso pin 4 is still going to be you know at a 5 volt potential so so really nothing has changed at this point pin 4 will still be at 5 volts we still
5:145 minutes, 14 secondswon't have any interrupts but what i can do now is connect the other side of this switch to ground and that way when we push the button
5:235 minutes, 23 secondsthen we'll have ground connected through the switch you know and this ground potential will pull this high or excuse me pull this low despite the resistor there
5:315 minutes, 31 secondsand then that'll pull this this pin for low and will trigger to the interrupt so now we can trigger the input by pushing that button
Chapter 6: Testing the counter
5:405 minutes, 40 secondsbut of course if we look at our interrupt handler for irq it doesn't do anything so this is not going to be very interesting yet so what i'm going to do is the interrupt
5:485 minutes, 48 secondshandler when this irq interrupt occurs is interrupt request i'm just going to increment a counter and so counter is just going to be a
5:555 minutes, 55 secondsbyte in memory it's going to increment that and actually i want to i want something bigger than a byte so so if we get a lot of interrupts we can count them all
6:036 minutes, 3 secondsso what i'll do is i'll say if the counter doesn't roll over so branch not equal so that means if the counter doesn't roll
6:116 minutes, 11 secondsover to zero then i want to i want to exit the interrupt so i want to branch not equal exit irq and then i'll make exit irq a label there
6:196 minutes, 19 secondsthat then returns from the interrupt but if the counter does roll over so it is equal to zero then i want to increment
6:286 minutes, 28 secondsthe next byte in memory and then once we increment the next byte in memory well then we can exit then we can exit the the interrupt handler here so basically this is just going to
6:366 minutes, 36 secondsincrement a 16 bit or a 2 byte counter every time we have an interrupt so it'll just count the number of interrupts we have
6:446 minutes, 44 secondsand counter will just be somewhere in memory so if we go back to the top of our program we have a few values in memory that were part of the program that i
6:526 minutes, 52 secondswrote in the last video where we're just converting a number from from binary and printing it on the screen in decimal and these are just in
6:596 minutes, 59 secondsin ram add zero to whatever so i'll just add that counter to ram as well and that'll be at address
7:077 minutes, 7 secondszero two let's see the last thing we had was at zero two zero four and that was six bytes long so if we four plus six is a
7:167 minutes, 16 secondsin hex so 0 2 0 a and that'll be 2 bytes long so
7:237 minutes, 23 seconds0 2 0 a and 0 2 0 b will be the location of our of our counter in ram so we've got our counter
7:307 minutes, 30 secondsand then the program we have is actually already set up to print a number because if you check out my last video basically what i was doing in that video was taking a number that's
7:397 minutes, 39 secondsin memory and it's just hard coded here is 1729 is just this 16-bit number and printing
7:477 minutes, 47 secondsthat on to the display in a way that we can see so instead of this number if we go back up here where that number is being read
7:557 minutes, 55 secondsinitialize the value of the number to convert well instead of printing the number we can print our counter so counter counter plus 1 and then this will print that 16 bit
8:038 minutes, 3 secondscounter to the display so we've got our interrupt handle that increments the counter and then we've got this program that prints the value of the
8:108 minutes, 10 secondscounter to the screen so we can see how many interrupts we get although if we look at this program it prints the the value and then when it
8:178 minutes, 17 secondsgets to the bottom here as soon as it's done printing it branches down to this this infinite loop it just uh we have a
8:258 minutes, 25 secondsloop label and then it just jumps to that loop label so it just sits in this infinite loop once it's done printing we don't want to do that what we want to do is when it's done printing we want to
8:338 minutes, 33 secondsgo back up to the top and print again in case the counter has has changed because of our interrupt so let's go up to the top here well not that far up
8:428 minutes, 42 secondsand we actually want to restart our loop here so once it's done
8:488 minutes, 48 secondsprinting it'll jump back up to this loop it'll re-initialize our message it'll then load the counter from memory again
8:568 minutes, 56 secondsinto value and then it'll go through the whole rigor mole of of converting that value into into into a decimal number and getting that onto the screen again
9:059 minutes, 5 secondsand then you know go back back up to the loop again so that'll that'll just sit in a loop and continually print out that number
9:139 minutes, 13 secondsalthough one thing we want to do is maybe once we get into this loop we want to clear the display each time although actually we can do better than clearing the
9:229 minutes, 22 secondsdisplay if we clear the display it'll just kind of flicker because it'll clear and then print and then clear and then print but if we change this to that i believe
9:309 minutes, 30 secondsthat is the command to tell the lcd to put the cursor back at the home so basically take the cursor and put it back at the top so instead of clearing the screen
9:389 minutes, 38 secondsand putting the counter on the screen it'll it'll put the cursor at the top and overwrite what was there before so that should cause the screen to flicker a little bit less so each time through the loop we'll
9:469 minutes, 46 secondsput the cursor back in the home position of the screen we will initialize the value to the counter value and then
9:539 minutes, 53 secondswe'll go through and print the counter okay i think the only other thing we need to do maybe is initialize the counter to zero before we enter the
10:0110 minutes, 1 secondloop so we can load a zero into the a register you can store that to the counter and actually store that to both bytes of the counter
10:0910 minutes, 9 secondsso we've got our counter zeroed and then we enter our loop and continually print the counter to the top left of the screen
10:1610 minutes, 16 secondsso the the program itself is not updating the counter at all it's just continually printing it so the only way the counter will actually update is the very bottom here
10:2410 minutes, 24 secondsin our interrupt request handler so when we get an interrupt request then we'll increment the counter and then because we're sitting in that loop continually
10:3310 minutes, 33 secondsprinting we should see the counter increment so let's save that and i'll assemble it and write it to the
10:4210 minutes, 42 secondseprom all right now let's put our eprom back in the circuit and see if it works
Chapter 7: Fixing the disabled interrupt
10:5110 minutes, 51 secondspower it up reset so we've got a zero and it should be continually just sitting in a loop
10:5910 minutes, 59 secondsand printing that zero every time because the counter is not changing but if we push the button that should cause an interrupt and we should see the counter increment
11:0811 minutes, 8 secondsso let's give it a try no it didn't work okay so it looks like it's not actually
11:1511 minutes, 15 secondsincrementing it when we give it the interrupt so what's going on well if we look at the data sheet we can see there is actually
11:2211 minutes, 22 secondsif we look in the what they call this the programming model these are the different registers that the processor has a register xy
11:3011 minutes, 30 secondsprogram counter stack pointer and so forth there's also a process status register and one of the bits in that register is irq be disable so interrupt request
11:3911 minutes, 39 secondsdisable so the interrupt request can actually be disabled and we might have to enable it in order for it to work
11:4611 minutes, 46 secondsand that actually gives a hint at what the difference between the interrupt request and the non-maskable interrupt might be so interrupt request is really just a
11:5411 minutes, 54 secondsrequest and the processor may or may not service it right away because it might be disabled whereas the non-maskable
12:0112 minutes, 1 secondinterrupt as the name might suggest maybe can't be disabled that way so how do we enable that well if we look over at the instruction
12:0912 minutes, 9 secondstable we can see there is an instruction somewhere in here here we go clear interrupt disable bit
12:1612 minutes, 16 secondsso cli is an instruction that will clear the interrupt disable bit so that should enable interrupts so let's add that to our program so go to the top of our program
12:2512 minutes, 25 secondshere and you know here we're sort of initializing stack pointer we'll do clear interrupt disable bit so
12:3212 minutes, 32 secondsadd that save that reassemble and rewrite the eprom all right so let's try
Chapter 8: Interrupt behavior analysis
12:4112 minutes, 41 secondsthis we've got our eprom whoops get it back in there lined up there we go
12:5012 minutes, 50 secondspower up so there we are we're at zero so now let's try triggering this interrupt oh there we go wow look at that
12:5912 minutes, 59 secondsso we triggered the interrupt and it looks like it incremented 5631 times so what's going on with that
13:0713 minutes, 7 secondslet's reset this and try again yeah 2720. so it looks like it's
13:1413 minutes, 14 secondsincrementing our counter more than once so what's going on is it it's it seems like perhaps
13:2313 minutes, 23 secondsyeah the shorter you push the button the fewer times it increments so maybe i can try to 971
13:3213 minutes, 32 secondsoh 647 that's pretty low it's actually kind of a fun game to try to see oh that's not too good
13:3813 minutes, 38 seconds870. 177. i think that's pretty good kind of a fun game to see how low you can go but but really what's happening is
13:4613 minutes, 46 secondsum the interrupt handler is being triggered as long as this line is low so that the number of times that the interrupt handler is being triggered it
13:5413 minutes, 54 secondsdepends on how long literally how long i'm pushing that button for and because we're running this processor at one megahertz it doesn't take very long to get through that interrupt handler a whole bunch of times in even a
14:0314 minutes, 3 secondsvery short button push like this but you can see every push it's hitting that interrupt handler a whole bunch of times so what's up with that well if we take a
Chapter 9: Understanding IRQ mechanics
14:1214 minutes, 12 secondslook at the description of the interrupt request line says the interrupt request input signal is used to request uh to request that an interrupt sequence
14:2014 minutes, 20 secondsbe initiated so when that happens the the program counter and the processor status register are pushed onto the stack
14:2714 minutes, 27 secondsand the interrupt disable flag is set so okay so once we enter the interrupt handler we're not going to get more interrupts now that's good
14:3614 minutes, 36 secondsbut then these values are used to return the processor to its original state prior to the interrupt so when we're done with the interrupt we do that return from interrupt it's going to go back to its prior state which
14:4414 minutes, 44 secondsis which is sort of what we'd expect and it says that the irq low level should be held until the interrupt handler clears the interrupt request source
14:5214 minutes, 52 secondswell what that's saying is that when we trigger the interrupt by by bringing this pin low it's saying that our circuit should
15:0015 minuteskeep the pin low until whatever condition triggered the circuit that is like me pushing the button is cleared by the interrupt handler
15:0915 minutes, 9 secondsitself so our code has to somehow cause me to stop pushing this button so that's sort of weird but that's what
15:1615 minutes, 16 secondsthis is saying it's saying the interrupt request low level should be held until the interrupt handler that's our code clears the interrupt
15:2415 minutes, 24 secondsrequest source and the reason for that is the idea that a computer might have lots of different things that trigger interrupts
15:3215 minutes, 32 secondsso you might have a keyboard and when you press a key it triggers an interrupt or you might have a disk drive and when data
15:3915 minutes, 39 secondsis is fetched and the data becomes ready it triggers the interrupt so the processor can read the data or you might have a network interface
15:4615 minutes, 46 secondsand when a packet comes in it triggers an interrupt uh so the processor can then read that packet and so you can have lots of different sources triggering interrupts and the
15:5515 minutes, 55 secondsprocessor has to in that interrupt handler the processor has to sort out with the source of the interrupt where the interrupt came from and with the 6502 the way that that
16:0316 minutes, 3 secondsworks is that you could have all of these different things sending interrupts into that same interrupt request pin and as long as you know your keyboard key
16:1216 minutes, 12 secondshasn't been read or your network packet hasn't been processed or your hard disk data hasn't been read then those various
16:1916 minutes, 19 secondsdifferent devices would keep that interrupt pin asserted and it's up to the code in the processor to communicate with the keyboard or communicate with the disk drive or
16:2816 minutes, 28 secondswhatever it is to read that data and then tell that keyboard disk drive whatever it is okay i've got your data you can clear the interrupt
16:3616 minutes, 36 secondsand so you can see a circuit like this really isn't set up to do that because we really what we would need is we would need some you know more complicated circuit than just a button
16:4416 minutes, 44 secondslike this so that the processor could you know talk to it over the bus and say okay i've acknowledged your button press
16:5216 minutes, 52 secondsyou you can release the interrupt otherwise as long as this interrupt is held low the processor is going to sit in that interrupt routine continually servicing interrupts
17:0017 minutesin fact you can see that if we reset this if i push the button you don't see it count up to 2230 you just see it jump to 2230.
17:0917 minutes, 9 secondsin fact if i hold this down you don't see it do anything because it's just sitting in that interrupt routine continually incrementing that counter and then when i release it
17:1717 minutes, 17 secondsthen it goes back to updating the display it actually is able to execute the rest of the program so this is maybe kind of an interesting demonstration but this would
17:2517 minutes, 25 secondsdefinitely not be the way that you would want to have a button trigger an interrupt on the processor but fortunately the 6522
17:3317 minutes, 33 secondsinterface adapter chip that we've got here uh does have some of the logic necessary to sort of uh provide that communication you know so
17:4117 minutes, 41 secondsyou could have the button hooked up to the 6522 and have the 6522 then send an interrupt you know hook the 6522 up to that
17:4917 minutes, 49 secondsinterrupt and have it kind of uh negotiate that and then the processor can talk to the 6522 and acknowledge that interrupt so i'll talk about that actually in a
17:5717 minutes, 57 secondsfuture video but for now let's actually look at the non-maskable interrupt because actually if we look at that we can see it actually behaves a little bit differently than
Chapter 10: Non-maskable interrupt (NMI)
18:0518 minutes, 5 secondsthe interrupt request so here it says a negative transition on the non-masculine interrupt input initiates an interrupt sequence after the current instruction is completed so
18:1418 minutes, 14 secondssince the non-mask will interrupt is an edge sensitive input an interrupt will occur if there's a negative transition while servicing a previous interrupt so that's kind of interesting
18:2218 minutes, 22 secondsso so to contrast that with the interrupt request the interrupt request anytime the interrupt request line here is is low so anytime like we're
18:3118 minutes, 31 secondsholding this button down we're going to get an interrupt request it's going to just keep firing that interrupt request whereas the non-maskable interrupt it's
18:3918 minutes, 39 secondsgoing to do it just on a negative transition so so just when we first push the button perhaps we'll get that interrupt request so let's actually try that let's uh let's
18:4718 minutes, 47 secondsswitch this around so the interrupt the non-maskable interrupt is on pin
18:5618 minutes, 56 secondsthere we go now maskable interrupt is on pin six so let's just move this from pin four to pin six and so pin six
Chapter 11: Implementing NMI handler
19:0419 minutes, 4 secondswe had uh tied high just like we had pin four so now we'll tie pin 4 high again so we don't get any more interrupt requests
19:1219 minutes, 12 secondsand we'll hook our button to pin 6 which is the non-maskable interrupt and of course this isn't going to do anything we reset
19:2219 minutes, 22 secondsthat's because we don't have a handler yet for the non-maskable interrupt but let's do that so if we go all the way down to the bottom of our
19:2919 minutes, 29 secondsprogram here here's our irq handler and here's our non-maskable interrupt handler so non-muscle interrupt handler is not doing anything
19:3519 minutes, 35 secondsbut we could do the same thing just copy we'll have to change our label
19:4219 minutes, 42 secondshere so we don't have a duplicate label so our non-maskable interrupt will basically be the same thing as our interrupt
19:5019 minutes, 50 secondsrequest in fact if we wanted to get fancy we could just do that have both labels point to the same place so either
19:5719 minutes, 57 secondsinterrupt will increment the counter so i'll save that assemble it
20:0520 minutes, 5 secondswrite it to the eprom i'll put the eprom back in the circuit here
Chapter 12: NMI testing and limitations
20:1420 minutes, 14 secondsand power up reset and we're back at zero and so now when we push the button that should trigger the non-maskable interrupt so the falling edge
20:2320 minutes, 23 secondswill trigger the interrupt just just one time on that falling edge so when i push the button we've got one interrupt because it's only triggering on the falling edge
20:3120 minutes, 31 secondsof that it's not triggering the entire time that the interrupt is asserted so even if i hold this down we still just get one interrupt
20:3820 minutes, 38 secondsso basically each time i push the button i'm getting an interrupt more or less i'm actually getting sometimes when i push the button i'll get a couple interrupts because the
20:4620 minutes, 46 secondscontacts in the button are um are bouncing so you know you push the button it might you know just briefly bounce and make
20:5420 minutes, 54 secondstwo contacts and the cpu would actually pick that up as as two interrupts so if you really wanted you know one uh
21:0121 minutes, 1 secondinterrupt per button push you might need to do some sort of a debouncing circuit you know something like i did for this clock module
21:0821 minutes, 8 secondswhich you could check out in in that video there where i talk about building a debouncing circuit but any event you might think the nmi is is a little more tempting to use right
21:1721 minutes, 17 secondsbecause the the behavior seems a little bit nicer right you get one interrupt per button push rather than having to uh you know build or or work with some
21:2521 minutes, 25 secondscircuitry in in this interface adapter uh like i'm going to talk about the next video where the the interrupt gets asserted and then the processor has to clear the interrupt
21:3321 minutes, 33 secondsthis seems much cleaner right you just have one button push you get one interrupt maybe you need a debounce circuit or something to clean up the the edges
21:4121 minutes, 41 secondsbut otherwise it seems like this is this is a better solution right but there's a couple drawbacks to the non-maskable interrupt one is that
21:4821 minutes, 48 secondswell it's not maskable which means that the interrupt can come in any time so if the processor is doing something that's very timing sensitive with the normal interrupt request the processor
Chapter 13: Data consistency issues
21:5621 minutes, 56 secondscould disable interrupts do that timing sensitive thing and then re-enable interrupts and check to see at that point whether there's actually an interrupt asserted and handle the
22:0522 minutes, 5 secondsinterrupt at that point whereas the non-maskable interrupt you know even if the processor's in the middle of doing something that's that's timing sensitive that that has you know that has to take a certain amount of time in
22:1422 minutes, 14 secondseach instruction you know the exact execution time of each instruction is accounted for and so getting an interrupt in the middle of that would throw off you know
22:2122 minutes, 21 secondsthat that timing sensitive operation another situation might be where the interrupt handler is doing something that conflicts with what your program is doing
22:2922 minutes, 29 secondsso we actually have that example here where our interrupt handler is incrementing the first byte of our counter and then potentially the second byte of our counter
22:3722 minutes, 37 secondsif we go up to our program here where we're actually reading the counter you know here we're reading the first byte of the counter and the second byte of the counter
22:4522 minutes, 45 secondsand it actually could be a problem if the interrupt happens somewhere in the middle here like let's say the interrupt happens right here in the middle so we read the first byte of the
22:5322 minutes, 53 secondscounter then the interrupt happens and changes potentially the first byte and second byte of the counter and then we come back from the interrupt and then we take the second byte of the
23:0123 minutes, 1 secondcounter and put that into the second byte of value well by the time we're done with this we could have a situation here where the first byte of a value is from what the counter was
23:0923 minutes, 9 secondsbefore the interrupt and the second byte of value is from what the counter was after the interrupt and so the the you know the two bytes together of value don't actually
23:1723 minutes, 17 secondscorrespond to any particular value of counter so we can work around this by disabling interrupts so set the
23:2523 minutes, 25 secondsinterrupt disable bit here before we do all this and then clear the interrupt disable bit at the end so then for these four lines we know we're not going to get any
23:3323 minutes, 33 secondsinterrupts so if the interrupt happens before this and updates the counter that's fine we'll get you know both right to the counter into value no problem and if the interrupt happens after this
23:4123 minutes, 41 secondsthen obviously fine as well will at least have a valid uh value to work with at that point so so really in most cases you want to use the regular interrupt
Chapter 14: IRQ vs NMI use cases
23:5023 minutes, 50 secondsbecause you you have things coming in a keyboard a press or a network packet or something like that you have that coming in you wanted to let the processor know about that so the processor doesn't have
23:5823 minutes, 58 secondsto spend cycles pulling or checking or whatever to see if someone pressed a key or whatever but you also want the processor to be
24:0624 minutes, 6 secondsable to disable that for short periods of time and do more you know urgent or timing sensitive things the other idea behind the way that the
24:1324 minutes, 13 secondsregular interrupt request works is that if you have multiple sources coming in causing interrupts any of those sources
24:2024 minutes, 20 secondscould bring that interrupt request line low and it'll hold it low until it's cleared and so the way you that would work is that the processor would see that
24:2824 minutes, 28 secondsinterrupt it would go into the interrupt handler and then it would check each of the potential sources for an interrupt so you know it'll check like oh did you push a button or it'll check you know did a
24:3624 minutes, 36 secondsnetwork packet come in or it'll check you know did something else happen and then as it checks each of those things it'll see oh yeah there was a button press and then it'll clear that and if
24:4524 minutes, 45 secondsthat was the only thing that caused the interrupt when it clears that then the interrupt line would go high again whereas whereas if there were maybe two things that caused interrupts then the processor would have to kind of
24:5324 minutes, 53 secondsgo back again and check everything and see what else cause might have caused an interrupt at that point so that's why these two interrupt lines behave differently like
25:0025 minutesthe interrupt request line is designed in a way that it can be shared by by many different types of things that could cause interrupts whereas the non-maskable interrupt you
25:0925 minutes, 9 secondsdon't normally want to use because it will interrupt literally anything even if you've got some you know very carefully crafted code that requires
25:1625 minutes, 16 secondsspecific timing so why would you want the non-maskable interrupt well one case might be you know if your circuit is about to lose power like or maybe it actually does lose
25:2525 minutes, 25 secondspower there is a split second perhaps you have a capacitor maybe a bigger capacitor that can power the circuit for just a split second
25:3325 minutes, 33 secondsyou could detect that power loss and use just that little residual amount of charge that's stored in that capacitor to power the processor just a little bit
25:4125 minutes, 41 secondslonger and fire that non-maskable interrupt and the processor could potentially do something to react to the fact that it's about to lose power even though it might only
25:4925 minutes, 49 secondshave a few milliseconds left and so in that case you really do want it to happen exactly when that interrupt happens you don't care about anything else it's
25:5625 minutes, 56 secondsit's the highest possible priority that the processor could have and that's really what the non-maskable interrupt is for so even though it seems maybe more convenient
Chapter 15: Conclusion and next steps
26:0526 minutes, 5 secondsat first to to use something like the non-maskable interrupt that's edge triggered and you just get a single interrupt per event that comes in that maybe seems a little bit more
26:1226 minutes, 12 secondsconvenient than the regular interrupt request line which for a very simple circuit like a button or something else that just like injects a single pulse
26:2026 minutes, 20 secondsand doesn't isn't able to really communicate fully with the processor you know there really isn't an easy way to just run the interrupt handler once with that so the non-vascular interrupt maybe
26:2826 minutes, 28 secondsseems a little bit simpler but it really isn't designed for for that use case you know really the right way to get this to work so that we get one interrupt per
26:3626 minutes, 36 secondsbutton push would be to use this as interface adapter and have it forward the interrupt and negotiate with the processor so the
26:4426 minutes, 44 secondsprocessor can tell it that it's read the interrupt and then it can clear the interrupt before the rest before the interrupt handler completes and so that's what i'm going to talk
26:5026 minutes, 50 secondsabout in the next video and at least in the meantime i've got kind of a fun game of trying to see
26:5726 minutes, 57 secondshow short a button press i can i can get away with here so at least i've got kind of an interesting game but anyway while i'm doing this remember
27:0627 minutes, 6 secondsyou can get all the parts and kits and everything for this project over at my website eater.net 6502
27:1527 minutes, 15 secondsand as always i want to thank my patrons for helping make these videos possible by each providing a small contribution per video you know that's really what makes it possible for me to continue making these