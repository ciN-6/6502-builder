Chapter 1: Introduction to the 6502
0:000 secondsWell, it seems like every programming tutorial starts out having you write a simple program that just prints out hello world
0:055 secondsand it's usually a pretty simple starting point because the programming language in this case Python and everything gets built on top of Does a lot of the work but what if we don't have any of that what if we just start with a microprocessor?
0:1616 secondsAnd how do we get from this to printing HelloWorld on a screen of some sort?
0:2121 secondsWell, this is the 6502 microprocessor and it's a real classic You can see from the date code that this one was manufactured in the third week of 1989
0:2929 secondsbut the design for this has been around since 1975 and versions of this chip found their way into many personal computers and game consoles in the 80s
0:3737 secondsBut believe it or not Even though the original design is 44 years old a version of the 6502 is still being manufactured today And in fact for reasons, I'll get into later. I'm gonna use this modern version
0:4848 secondsand so here it is and here's the datasheet Ford and you can see the data sheets only about 30 pages long, but well
0:5454 secondsLet's start take a look at the pinout for this and start hooking up some of these pins to see what we can get it To do you can see there's a description here as well
1:011 minute, 1 secondFor what each of the pins are and if we flip back a couple pages You can see a more detailed description of each of the pins and exactly what the function is
1:111 minute, 11 secondsBut let's start with the power pin. So VDD is positive power VSS is the ground so I'll put the microprocessor on a breadboard here and
Chapter 2: Powering the microprocessor
1:191 minute, 19 secondsVDD is pin eight and that's our positive power supply So I'll connect that to the positive power rail of our breadboard and then VSS is pin 21, so that's ground
1:281 minute, 28 secondsSo I'll connect that to the ground rail on the breadboard So at this point if we connected five volts here to our breadboard it would power up the microprocessor
1:351 minute, 35 secondsbut it's not gonna do very much because we need to connect some of these other pins and if we look at these pins you Know some are going to be inputs and some are going to be outputs and the outputs
1:431 minute, 43 secondsI'm not gonna worry about too much just yet. Yes, for example Pin 1 here is vector pol and we can see here that is an output and it indicates, you know some particular condition
1:511 minute, 51 secondsBut if we don't care about what it's outputting then we don't need to connect it to anything to get the processor to work Yeah, but that's not the case for pin 2 your pin 2 is the ready pin and that's it
2:002 minutesAnd you can see that's an input and so it is going to matter to the processor what we hook this to and in fact the ready signal indicates so whether the processor is going to run or orbit or halt and
2:092 minutes, 9 secondsSo if we want it to run we need to hook pin 2 to 5 volts It's now I'm basically going to do same thing for the rest of these pins, you know any pins that are inputs
2:172 minutes, 17 secondsI want to hook to something reasonable. That'll get the microprocessor to run and so I'll just go pin by pin So pin three here five 100. That's an output
2:252 minutes, 25 secondsSo I'm not gonna worry about that Pin four is the IR QB that's interrupt request and that that's an input and bringing it low will trigger an interrupt
2:332 minutes, 33 secondsSo I'll just high it high for now so that we're not triggering an interrupt Pin five MLB that's a memory lock. That's another output. So I'll leave that alone and it might be that's the non-maskable interrupt
2:432 minutes, 43 secondsSo just like the regular interrupt request here Bringing it low triggers the non-maskable interrupt. So I'll tie that high as well
2:492 minutes, 49 secondsSo we're not triggering that sync is another output. So we'll connect that to anything yet VDD, of course. We already have that connected
2:552 minutes, 55 secondsthat's our positive power supply and then we have this a zero all the way around through a 15 and these are the sixteen address lines and so they're actually all outputs
3:043 minutes, 4 secondsSo I'll leave them unconnected for now as well in the mix. We have these these eight pins here d0 through d7 That's the the data bus and these can actually be inputs or outputs
3:143 minutes, 14 secondsand in fact the next pin here this rwb pin 34 That's an output signal that tells us whether the processor is using the data pins for input or for output
3:223 minutes, 22 secondsSo this read/write signal and on pin 44 34 if that's high then that means the data bus pins are inputs And if that's low then it means the data bus pins are our outputs
3:313 minutes, 31 secondsSo for now I'm going to leave these unconnected, but we will need to come back here and connect something to these So moving on NC is no connect. So that means we actually shouldn't connect anything to that. So that's easy
3:423 minutes, 42 secondsIn 36b II that's bus enable and that's another input so the bus enable signal needs to be high in order for the processor to put anything out on either the address bus or the
3:513 minutes, 51 secondsData bus. So basically we want that to be high all the time. So I'll connect pin 36 to 5 volts So it's high and then we get to pin 37 is phi2 and that's the clock input and you know
4:024 minutes, 2 secondsLike all computers. We need a system clock in order to provide timing toward the microprocessor and You know the original 6502 used a 1 megahertz clock
4:114 minutes, 11 secondsBut this modern version that I'm using is a bit more flexible so we can actually run it up to 17 megahertz You know an easy way to provide a clock input is to use one of these crystal oscillator modules, you know
4:214 minutes, 21 secondsThis one for example is 10 megahertz And so if we just connected ground and 5 volts here It would output a 10 megahertz clock that could then just connect directly to pin 37 up here
4:304 minutes, 30 secondsBut in this video, I actually want to run the clock much slower so we can really see what's going on So I'm not going to use this instead
4:364 minutes, 36 secondsI'm going to use this clock module that I built in some previous videos for for my other breadboard CPU project and If I power this up you can see us it gives us a clock pulse that we can actually adjust
Chapter 3: Connecting the clock
4:464 minutes, 46 secondsSo I can slow it down or speed it up and and we can also halt it and Then single-step it so we can get nice single clean clock pulses that way
4:564 minutes, 56 secondsAnd if you want to know more about how this works, you know I've got several videos that walk through it all and explain how the the five five five timer that we're using works in a stable monostable and by stable modes, so
5:065 minutes, 6 secondsYou know check that out there If you're if you're interested there in any event, I'll connect this clock here to pin 37
5:135 minutes, 13 secondswhich is our clock input over here and Let that clock run and this is where it's actually really important that I'm using the modern static version of the 6502
5:225 minutes, 22 secondsBecause the datasheet here says that phi2 can be held in either the high or low state and it'll preserve the contents of internal registers
5:295 minutes, 29 secondsAnd that's actually not the case with the original 6502 If the clock for this stopped or got too slow, it just wouldn't work
5:365 minutes, 36 secondsYou'd lose the contents of the internal registers But but here because we're using this this modern the W 65 c02 which is a fully static design
5:455 minutes, 45 secondsWe can stop the clock and we can single-step it which is which is really nice and so that's the clock pin 37 and so just for the last couple of pins pin 38 is set overflow and
5:555 minutes, 55 secondsthat that's an input but the datasheet basically says it's not recommended to do anything with it other than just high and high so so that's what I'll do and
6:026 minutes, 2 secondsThen pin 39 5 - oh, that's an output So we won't do anything with that and then pin 40 is the reset signal which normally needs to be tied high when the processor
6:116 minutes, 11 secondsIs running but will want to be able to bring it low to reset the processor So what I'll do is I'll tie it high through a 1k resistor So now it's tied to 5 volts through that 1k resistor
6:216 minutes, 21 secondsBut then what I'll do is I'll add a button here and then I'll connect the other side of the button to ground that way When we push the button that will short this pin to ground and and and trigger a reset
6:316 minutes, 31 secondsOtherwise if we're not pushing the button it won't be shorted to ground and it will be tied to 5 volts through that resistor And so that ought to take care of pretty much everything
6:376 minutes, 37 secondsWe need to set up just to get the processor to do something. And so I've connected power across here So if we just plug in five volts over here, then that should power up everything and of course
6:476 minutes, 47 secondsWe've got the clock running. So we hit the reset button here. That should reset the microprocessor And now the processor is is maybe doing something But but what is it doing? How can we figure out what's going on here?
6:596 minutes, 59 secondsWell, you know, of course We still have a bunch of output pins here that we haven't hooked anything yet So we could hook up some of those output pins, you know to drive some LEDs and see if they're doing anything
7:087 minutes, 8 secondsSo let's give that a try I'll add a couple LEDs here that we can use to look at some of the outputs from the microprocessor and Then I'll connect a few of the address lines to them
7:177 minutes, 17 secondsAnd so I'm just connecting up the first five address lines a zero through a four And then I'll connect the other side of the LEDs to ground through 220. Ohm resistors and okay, so
Chapter 4: Monitoring address lines
7:297 minutes, 29 secondssomething's going on here, you know the process is doing something but you know, I'm not really entirely sure what so How can we get a better picture of what's going on here?
7:387 minutes, 38 secondsyou know well We could certainly add a bunch more LEDs to look at the rest of the address lines and maybe look at some of the data lines and maybe some of these other output signals, but you know
7:467 minutes, 46 secondsThat's that's a lot of LEDs and it's gonna be really hard to keep track of everything going on, you know Especially if we're trying to sort of figure out kind of a pattern over over a period of time
7:547 minutes, 54 secondsYeah, but there are tools we can use to make analyzing a digital circuit like this easier So, for example, we could use a logic analyzer which has a whole bunch of inputs
8:028 minutes, 2 secondsand you know the one I've got has 16 inputs here and we can hook each of these inputs up to a separate signal and
8:088 minutes, 8 secondsuse the logic analyzer to capture what's going on over a period of time so we can analyze it and Then if we capture while the circuit is running what we get is a display like this that tracks each of the signals
8:188 minutes, 18 secondsSo here we can see all of our address lines and you know, maybe you try to figure out from this, you know What's going on?
8:238 minutes, 23 secondsAnd so logic analyzer is great, especially for a high-speed circuit with a lot going on But for something lower speed like this that we can actually run and we in fact want to run pretty slow
8:328 minutes, 32 secondsYeah, I think a logic analyzers is overkill, you know I think I'm much better and definitely less expensive tool is actually just in Arduino
8:408 minutes, 40 secondsbecause if we want to monitor what these address lines are doing we could just hook them up to inputs on the Arduino and have the Arduino just read whatever is on each of these pins and
8:478 minutes, 47 secondsYou know, especially something like this Arduino mega. It's got, you know, something like 50 digital inputs So way more than the 16 inputs that we have on
8:558 minutes, 55 secondsNice logic analyzer like this the drawback, of course is you know, the Arduino is much slower, you know We can read millions of samples per second with a logic analyzer. But that's fine, you know for running our clocks slow enough
9:049 minutes, 4 secondsThat's that's not going to be a big deal So forget the logic analyzer out of the way and also get these LEDs out of here
9:119 minutes, 11 secondsThen what I can do is hook those 16 address lines up to 16 of the digital i/o pins on this Arduino, you know
9:179 minutes, 17 secondsSo just like the logic analyzer the Arduino can then keep track of you know, what each address line is doing
9:229 minutes, 22 secondsso I'll connect this ribbon cable with 16 connectors over to 16 of the digital inputs on the Arduino and
Chapter 5: Using an Arduino for analysis
9:309 minutes, 30 secondsOn the other end. I'll connect to the 16 address lines And also need to connect the ground
9:369 minutes, 36 secondsOf course and so once I've got the 16 address lines then connected into 16 digital i/o pins of the Arduino
9:429 minutes, 42 secondsI don't need to program the Arduino to read each other's address lines and show us what it's doing Okay
9:489 minutes, 48 secondsSo I'll start by listing out the 16 pin numbers that I used and I guess I could use any of the digital i/o pins on the Arduino But these are the 16 pins that I used for the address
9:579 minutes, 57 secondsStarting with a 15 which is on pin 22 And going to a 0 which is on pin 52 at the bottom then in the setup function. I'll loop through all 16 pins and
10:0610 minutes, 6 secondsSet the pin mode for each 2 Input and so what that does is just sets all 16 of these pin numbers here
10:1210 minutes, 12 secondsIt just it just goes through all 16 of them and sets them to input and then in the loop function here I want to I want to go through each of those same pins again
10:2110 minutes, 21 secondsAnd here I want to actually read each bit. I think digital read returns a boolean
10:2710 minutes, 27 secondsSo if I want a 1 or a 0 here and I can say if it's true, I want a 1 otherwise I want to 0 and
10:3310 minutes, 33 secondsthen what I can do is I can assign this to an integer and then after we have that 0 or 1 we can we Can print that to the serial monitor?
10:4010 minutes, 40 secondsThen after we've printed all 16 bits here, then we'll print a new line. So this ought to read all 16 bits
10:4610 minutes, 46 secondsFrom from pin 22 which is which is address 15 all the way down to address 0 and print each bit in order
10:5310 minutes, 53 secondsAnd then print a new line. It'll just keep doing that And of course in our setup, we need to initialize the serial port up here. So we'll initialize the serial port to
11:0111 minutes, 1 second57600 which is just a standard speed. Okay. So this oughta continually read those 16 bits and print them on the serial
11:0911 minutes, 9 secondsSo let's give it a try. I'll connect the Arduino up and then compile and upload the sketch There we go now if I open up the serial monitor
11:2211 minutes, 22 secondsHey we are seeing Or saying some numbers and so it looks like we're getting what we're getting something. But how do we make sense of this?
11:3011 minutes, 30 secondsYou know, it looks like it's just kind of spewing a bunch of ones and zeros that are changing, you know Maybe on every clock pulse, or maybe it's every other clock pulse
11:3811 minutes, 38 secondsIt's actually kind of hard to tell um, in fact that actually that's a good question You know It'd be really helpful if we can correlate what we're seeing here from the Arduino with the actual clock pulses and unfortunately
11:4811 minutes, 48 secondsWe've got lots more i/o pins here on the Arduino. So let's look the clock pin up as well So I'll connect the clock to pin 2 here on the Arduino
11:5711 minutes, 57 secondsAnd I'll close the serial monitor here And I'll define clock to be pin 2 and then in the setup function here
Chapter 6: Analyzing clock with Arduino
12:0512 minutes, 5 secondsI'll set the pin mode for clock to input and Then rather than reading the clock pin and displaying it like we're doing with the address lines here
12:1212 minutes, 12 secondsWhat what I'm gonna do is I'm gonna have the clock pin trigger and interrupt so in the setup here what I'll do is I'll attach an interrupt to
12:2112 minutes, 21 secondsThe the interrupt for the clock pin and actually only some of the pins on the Arduino support interrupts But but pin 2 is one of them so we should be ok here
12:2912 minutes, 29 secondsand then what we'll do is we'll have the interrupts call a function called pawn clock and we'll do that on the rising edge of The clock signal when it transitions from low to high then what I can do is I can create that on clock function here
12:4012 minutes, 40 secondsand Then if I move all this stuff from the the loop function into the on clock function
12:4812 minutes, 48 secondsInstead of just constantly looping and printing out the address pins It'll just read and print out the values of the address pins once per clock pulse
12:5412 minutes, 54 secondsAnd so my you know, Arduino loop function actually doesn't do anything The only time we do anything is when we get a clock pulse and then we just print the address once so
13:0213 minutes, 2 secondsLet's give this a try. Well, go ahead and upload that And I'll bring up the serial monitor and now we're getting just one line per clock pulse
13:1413 minutes, 14 secondsSo now if I the clock you can see it stops and then I can actually single-step it
13:2313 minutes, 23 secondsSo, that's great but you know the actual data we're getting still doesn't make a whole lot of sense at least not to me So let's uh, let's try looking at a few more pins, you know, so we're looking at the address lines here
13:3313 minutes, 33 secondsBut you know, we could also look at the data bus, right? There's another 8 bits here that that represents the data bus So let me hook those pins up to the Arduino as well
13:4113 minutes, 41 secondsOkay. So now what I've got is I've got the odd pins here from 39 to 53 are now monitoring the the data bus going from d7 down to d0
Chapter 7: Monitoring the data bus
13:5213 minutes, 52 secondsAll right. So now that I've got the the eight data pins hooked up I'll go back to the Arduino and I want to kind of do the same thing So first, I'll list out all of the pin numbers for the data bus
14:0214 minutes, 2 secondsOkay, so it's gonna be 39 through 53 to the odd numbers So those are my data pins and then I'm gonna initialize in the same way. So I'm just going to loop through all
14:1014 minutes, 10 secondsThe data pins, of course instead of 16. There's 8 of them and They aren't the address pins. They're the data pins
14:1814 minutes, 18 secondsSo this will loop through and set the pin mode for each of the eight data pins to input Then in the on clock function down here, I'm gonna kind of do the same thing
14:2614 minutes, 26 secondsSo I'm just going to copy this loop the pit prints the 16 address lines And we'll duplicate that
14:3614 minutes, 36 secondsAnd we want to print the eight data lines So, there we go and then between these two
14:4514 minutes, 45 secondsWe'll just print a few spaces the other thing I can do here to make it easier to sort of interpret what's going on is instead of just printing out the
14:5114 minutes, 51 secondsBinary ones and zeros like we are we could print the values in decimal or actually in hexadecimal So to do that what we need to do is compute the value that we're reading
15:0015 minutesSo what I'll do is at the beginning of here where we read each address, I'll start with the address equal to zero
15:0815 minutes, 8 secondsThen each time we read a bit I'll shift whatever address is over one bit and Then add the bit that we just read
15:1615 minutes, 16 secondsSo now after we read all sixteen bits This address variable will have the address value in it as a number and actually our address isn't ever going to be negative
15:2415 minutes, 24 secondsSo let me make this unsigned So, there we go So we get to the end of this loop our address will equal equal whatever the the address actually is
15:3115 minutes, 31 secondsAnd then I can do the same thing for the data Start with data equal to zero each time and then each time we read a bit
15:3815 minutes, 38 secondsWe'll ship the data left one bit and add the new bit So by the time we've read all eight bits the first bit will have been shifted to the left seven times
15:4615 minutes, 46 secondsSo now we've got the address and data as integers. We can just print them out So I'll use s printf so I can format them to a string and I'll call that string output and then I'll print the address
15:5515 minutes, 55 secondsas a four digit hex number and the data is a two digit hex number so address and data
16:0316 minutes, 3 secondsThen I want to actually print out the formatted output And of course, I actually need to define output up here
16:1416 minutes, 14 secondsSo just make that a character string 15 should be long enough, okay And then one last thing I want to add here is remember that the eight bits that we're looking at the 8 data bits
16:2316 minutes, 23 secondsCan either be inputs or outputs and that's actually what the next pin here indicates this read/write pin. So that's this Pin here indicates whether the data bus is is either inputting or outputting from the processor?
16:3616 minutes, 36 secondsSo this read/write pin is high Then it means the processor is reading from the data bus and if this is low then it means it's writing to the data bus
16:4316 minutes, 43 secondsSo be good to keep our eye on this read/write signal as well So what I'm going to do is I'm going to hook that up to pin 3 over here
16:5216 minutes, 52 secondsThen in the code i'll define read write as pin 3 then in the setup function We'll set the pin mode for the read/write pin to input
16:5916 minutes, 59 secondsso the Arduino can read you can tell us what that pin is doing then when I print everything to the output here what I Want to do is is also print out what that read/write pin is doing
17:0617 minutes, 6 secondswhat I'll do is add a character to our output string to indicate if the processor is reading or writing to the data bus and then the actual character will be based on what the Arduino reads from that read write pin and
17:1617 minutes, 16 secondsThis digital read returns true or false But we can say that if it's true print and our since that means the processor is reading for the date of us
17:2517 minutes, 25 secondsOtherwise if it's false print a W since that means it's writing to the data bus Okay. Now let's run this and see what happens
Chapter 8: Adding a predictable signal
17:3417 minutes, 34 secondsYeah, it looks like I missed a comma here Run this and see what happens. There we go. Looks like that's working better. I'll bring back our serial monitor and
17:4517 minutes, 45 secondsI guess we need to start our clock And there we go now it's doing something
17:5317 minutes, 53 secondsOk, so it looks like it's doing something but you know It's it's not really clear to me what it's doing exactly you can see the address is sort of jumping around The data is jumping around to different values
18:0318 minutes, 3 secondsSometimes it's reading sometimes it's writing But you know, honestly, I'm not really sure what's going on here
18:1018 minutes, 10 secondsBut one thing that is kind of interesting is is you can see at least sometimes it is trying to read from the data bus
18:1518 minutes, 15 secondsYou know, so each time we see this this read here and it's essentially treating those 8 data pins as inputs All right, so it's actually treating these pins here as inputs
18:2518 minutes, 25 secondsAnd you know, there's really nothing connected to them other than the Arduino and the Arduino is just monitoring them So there's nothing connected to these 8 pins that's driving them
18:3218 minutes, 32 secondsSo whenever the processor tries to read data from those pins, it's really just gonna get garbage, you know So if the processor is just kind of reading garbage whenever it reads from those data pins, you know
18:4118 minutes, 41 secondsI guess I would sort of expect it to behave kind of randomly But one thing we could try is we could actually try Connecting those data pins to some kind of predictable signals so that the processor isn't just reading garbage
18:5118 minutes, 51 secondsYou know, let's let's actually try that So what I'll do is I'll tie each data bit here either to ground or to 5 volts
18:5818 minutes, 58 secondsAnd actually what I'm doing is I'm tying each to either ground or 5 volts through a 1k resistor You know that way when the processor is reading from the data bus
19:0619 minutes, 6 secondsThen it'll see whatever voltage is on the other side of that resistor either 5 volts or ground So interpret is either a 1 or a 0 but if the
19:1519 minutes, 15 secondsProcessor outputs something then. It'll be able to drive the output either to 0 or 5 volts and then You know worst case they'll be like a 5 volt difference across that resistor, which is no big deal. So
19:2519 minutes, 25 secondsIn other words these resistors that I'm putting that I'm adding here are just kind of setting a default value But you know if the processor outputs something different then you know, no big deal
19:3319 minutes, 33 secondsand so now I'm hooked these resistors to your either ground or 5 volts in a particular way so that the data that the processor is going to read is going to be
19:4119 minutes, 41 secondsone one one zero one zero one zero And you know I picked that particular pattern for a reason as you'll see in a minute
19:5119 minutes, 51 secondsBut anyway, let's let's take a look at what it's doing Yeah, so right away, you'll notice it's behaving a lot more predictably. So, you know a couple things you'll notice one
20:0020 minutesIt's it's always reading there It seems to be always reading and of course what it's reading is ei in hex Which is the the one one one zero one zero one zero, that's the value that I hard-coded those resistors
20:1020 minutes, 10 secondsSo it's reading the value that I set there but it's but it's always just reading. That's all it's doing It's not reading and writing and the address is behaving much more
20:1920 minutes, 19 secondsSanely, I guess you can see the address is just counting, right, you know, so it's you know Ffff e F 80 81 82 83. So it's just counting up in hexadecimal obviously
20:3020 minutes, 30 secondsBut it's just counting. So something about providing the that hard-coded input is Helping it behave much more predictably. So let's let's take a closer. Look at what's going on here
Chapter 9: Reset sequence analysis
20:4120 minutes, 41 secondsSo remember, I've got this reset button here. And when I when I press it, you'll you'll see something happens here the address is kind of jump around a little bit and
20:4920 minutes, 49 secondsThen it kind of settles down into that same pattern that we saw before where it's just counting here and in in hexadecimal And so this is kind of interesting that it seems to have this sort of behavior where it's counting. But then if I hit reset
21:0121 minutes, 1 secondYou'll see it kind of goes through some other interesting little behavior and then it just settles right back down into that You know sort of hexadecimal or binary whatever counting behavior that it was doing before so
21:1221 minutes, 12 secondsReset is doing something as I know if we look at the data sheet There's actually a description of what the reset signal does and it says it'll initialize the microprocessor and start program execution. Okay
21:2121 minutes, 21 secondsAnd it says when a positive edge is detected. There'll be a reset sequence lasting seven clock cycles so let's take a look at that a
21:2921 minutes, 29 secondshold reset here and Then stop the clock and
21:3621 minutes, 36 secondsthen what I'll do is clear the monitor output here and So the reset sequence is seven clock cycles. So let's do that was pulsed the clock seven times 1 2 3 4 5 6 7
21:4821 minutes, 48 secondsAnd so that's what we get. So that's that's apparently the reset sequence It's not really clear what it's doing, but I guess it's it's going through its reset sequence. Whatever that might be
21:5721 minutes, 57 secondsSo let's look back at the datasheet. Right? So it says there's a reason sequence lasting seven clock cycles
22:0222 minutes, 2 secondsthen it says the program counter is loaded with the reset vector from locations fffc the low byte and fffd the high byte and
22:1022 minutes, 10 secondsIt says that's the start location for program control So let's keep going here. So we got we got the first seven steps here and that's sort of the reset sequence
22:1722 minutes, 17 secondsI'm not really sure what exactly it's doing there, but presumably it's resetting itself. So let's advance the clock one more time And now what we see is it's reading at address fffc
22:2722 minutes, 27 secondsso it's sending the address to ffff see and it's reading and so that's interesting because we just saw ffff see as being something that The reset would do is that it would read from fffc and then it would read from ffff D
22:3722 minutes, 37 secondsAnd it said that would be the start location for program control So, let's see what it does next so next it's going to read from fffd and
22:4322 minutes, 43 secondsSo it's doing these two reads write F of FC and F of F D and it's reading from the data bus and each time
22:4922 minutes, 49 secondsIt reads from the data bus it gets ei, right because that's just what I've you know hardwired in there with those resistors And so the datasheet says that the program counter is loaded with that
22:5922 minutes, 59 secondsSo so inside the processor there's a program counter register and Now it's loaded with a low byte of ei because that's what it reads because that's what it always reads and a high by TVA
23:0823 minutes, 8 secondsSo in other words, the program counter is EI EI and then it says this is the start location for program control. Okay
23:1523 minutes, 15 secondsSo the start location for program control in our case is EI EI So I've gone through this seven clock cycle reset sequence. We've read the reset vector from from these two locations fffc
23:2623 minutes, 26 secondsAnd if if F D and and so on the next clock pulse, it's actually going to start running the program So, let's see what happens
Chapter 10: Instruction execution
23:3523 minutes, 35 secondsSo if I advance the clock once Look at that now the address is EI EI And that actually makes sense because the processor is just starting to execute a program and you know during that reset sequence
23:4523 minutes, 45 secondsWe saw that EI EI was going to be the start location for program control. So now the processor is actually
23:5123 minutes, 51 secondsTrying to run a program and so it goes to address EI EI, you know It sets its address pins to that address and it reads from the data bus
23:5823 minutes, 58 secondsAnd so what it's doing is it's saying, okay. This is the first address of a program So, let me try to read an instruction at that address
24:0524 minutes, 5 secondsSo it sets the address and it reads and so in this case when it reads it gets EI again And so now it's going to try to interpret EI
24:1324 minutes, 13 secondsAs an instruction and actually try to execute it So of course that raises an interesting question, which is you know, how is the processor going to interpret ei as an instruction?
24:2124 minutes, 21 secondsWell if we look in the datasheet We can find this up code matrix and then we can see if the most significant digit is an E And then the other digit is an A
24:3024 minutes, 30 secondswe come over here and we find out that the opcode for ei is no op and That's the that's the instruction for no operation. So so ei is the opcode for for no opt for no operation
24:4124 minutes, 41 secondsSo basically the processor is going to do nothing And so if we pulse the clock again We can see after presumably doing nothing the address increments and it reads the next instruction in our in our program
24:5124 minutes, 51 secondsI guess if you want to call it that which of course is another no op and if we just keep keep pulsing that clock this is going to go on forever and
24:5924 minutes, 59 secondsIt's going to keep reading no op instructions advancing the next address reading and o op and so on well The one thing you might notice here is that actually it looks like I have to pulse the clock twice for it to advance to
25:0925 minutes, 9 secondsThe next address so it almost seems like the no op instruction is taking two clock cycles to execute and in fact, that's right
25:1525 minutes, 15 secondsIf we come back to the opcode matrix table here, you see that no op has this little eye underneath there And that means that's the the addressing mode if we flip back a couple pages here. You can see in the addressing mode table
25:2625 minutes, 26 secondsI is implied You can see for the chip. We're using instructions that use that implied addressing mode Take two clock cycles or two, you know, the instruction time is two clock cycles
25:3625 minutes, 36 secondsAnd if I just let this run that's what we see, you know, we see it just reading that that ei there to see it reading that no op instruction and
25:4325 minutes, 43 secondsEvery two clock cycles it advances to the next address and reads another no op instruction and just keeps doing nothing forever
25:4925 minutes, 49 secondsAnd so hopefully you can see that the microprocessor here is initializing and it's trying to fetch and execute instructions And so, you know right now we're not able to feed it instructions from anything other than you know
25:5925 minutes, 59 secondsLiterally hardwiring the no op instruction but in the next video I'll hook up a ROM chip that we can program with some different instructions that the processor will be able to
26:0826 minutes, 8 secondsFetch using different addresses and you know, see if we can use that to actually write some sort of a hello world program
Chapter 11: Conclusion and next steps
26:1526 minutes, 15 secondsNow if you'd like to follow along with these videos and build your own simple computer with the 6502 microprocessor I've gathered all the parts that I'm going to be using into this series into a kit
26:2426 minutes, 24 secondsAnd so this is what I'm going to be building towards in these videos, you know Something with a simple display and some a couple buttons and then all you know walk through programming a you know a game or something
26:3326 minutes, 33 secondsin assembly language You know, there's obviously a lot more stuff in this kit than what I covered in the video You know, I've got RAM and ROM chips and all card sorts of input and output stuff
26:4226 minutes, 42 secondsBut I'll get to all that in future videos So for more information about getting one of these kits, you know, check out my website at eater net slash 6502
26:4926 minutes, 49 secondsThere's also some information there about a few other things that you'll need that I didn't include in the kit like an EEPROM programmer Which he'll definitely need in order to program the computer
26:5726 minutes, 57 secondsAs well as a kit for the clock circuit that I used in this video and the Arduino mega that I used in this video