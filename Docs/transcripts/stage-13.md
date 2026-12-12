Chapter 1: Introduction to PS/2
0:000 secondskeyboards are one of the most familiar computer input devices and for many years this ps2 interface was ubiquitous it also happens to be a relatively
0:077 secondssimple interface which makes it great for interfacing with a home built computer like the 6502 and if you don't happen to have a home built computer
0:1414 secondswell check out eater.net 6502 for kits and links to all the videos on my channel on how i went about building this but
0:2222 secondsanyhow if we look at this ps2 connector you can see there are six pins in here and actually only four of them are used two of them
Chapter 2: Analyzing the connector
0:3030 secondspins three and four provide power to the keyboard and then the other two pins five and one are clock and data
0:3737 secondsfor communication with the keyboard so that the keyboard can send information about keystrokes now to connect to these pins i'm going
0:4444 secondsto use a cable here that has the opposite connector and i can just use this and i'm just going to cut this
0:5151 secondsend off and then strip off the insulation to get to the wires inside and inside here we've got
1:001 minutelooks like four wires red black orange brown as well as the shield so go ahead and strip these as well
1:081 minute, 8 secondsthey're thin enough i can just use my fingernails and i'll just twist these to kind of clean everything up so there we go now we can get to all the
1:161 minute, 16 secondswires and it actually only breaks out the four wires because there's only as we saw only four pins being used as well as the shield which i guess will just connect
1:241 minute, 24 secondsto whichever one of these is ground and now to figure out which pin is which we can use a multimeter so this is the ground pin here
Chapter 3: Testing the signals
1:321 minute, 32 secondsso let's see which of these is ground
1:401 minute, 40 secondslooks like maybe the orange one so the orange one is ground and i can just go ahead and twist that to the shield because we want the ground
1:481 minute, 48 secondsand the shield connected and then go ahead and figure out the other pins so 5 volts is that pin so let's see
1:571 minute, 57 secondsso 5 volts is black that figures it's kind of confusing and then the data pin is pin 1. i
2:052 minutes, 5 secondsbelieve it's that so data is red and then clock is pin five right here so that ought to
2:132 minutes, 13 secondsbe the brown one sure enough so here's what we found so ground and power are orange and black
2:222 minutes, 22 secondsand the clock is brown data is red and if we want to go ahead and hook up power i've got a five volt adapter here that we can use
Chapter 4: Powering the keyboard
2:312 minutes, 31 secondsand we just need to hook these up to the orange and black and what i'll do is i'll just use these little jumper cables here so we'll hook
2:392 minutes, 39 secondsup the 5 volts from the power adapter to the black wire
2:482 minutes, 48 secondswhich is we found is the five volt wire and then i'll hook up ground from the power adapter
2:562 minutes, 56 secondsto the orange and the shield which is ground here and so now we still don't have anything hook up to
3:043 minutes, 4 secondsthe brown and the red which are the clock and data but we do have power hooked up so if we plug the keyboard in let's see what happens
3:123 minutes, 12 secondsand you see those lights flash so the keyboard got power but of course we don't have the clock and data hooked up so you know nothing's gonna
3:203 minutes, 20 secondsnothing's gonna work but now let's take a look at what those clock and data pins are doing so now to see what signals the keyboard
Chapter 5: Oscilloscope analysis
3:273 minutes, 27 secondsis generating on the clock and data pins i'm gonna hook up an oscilloscope probe so i'll connect the ground to this ground here and then i'll hook a
3:363 minutes, 36 secondsprobe up to the clock pin and then i've got a second probe here that i'll hook up to the data pin and i'll connect the ground
3:453 minutes, 45 secondshere as well all right so we've got our clock and data hooked up to the scope here so if we start pressing some keys it looks like
3:533 minutes, 53 secondssomething's happening there let's uh zoom in and let's see adjust these there we go so we have
4:014 minutes, 1 secondclock and data and it looks like we're getting some kind of signal here so we have our clock which has a bunch of clock pulses and then we have the data down here
4:104 minutes, 10 secondsand it looks like on each clock pulse you know the data is either going to be a zero or a one so we're getting just a series of bits that are coming out of the keyboard
4:174 minutes, 17 secondswhich makes sense and you'd expect a different series of bits depending on which key we press and sure enough it looks like as we
4:254 minutes, 25 secondspress different keys we're seeing different data show up here so that's really cool but what can we do with this
4:334 minutes, 33 secondshow would we actually interface with this and hook it up to a computer or something like that how do we extract all of these bits so one thing we might want to do is
4:404 minutes, 40 secondsconvert this serial bit stream where we just have two signals clock and data and convert it into a parallel stream where we have
4:474 minutes, 47 secondswe actually have eight data bits on separate wires that we can then interface into you know a computer bus now whenever i think about converting
Chapter 6: Serial to parallel conversion
4:554 minutes, 55 secondsa serial clock and data into a parallel interface you know i think about using a shift register um and the 74 hc 595 is very
5:035 minutes, 3 secondspopular shift register and basically what happens is on each clock pulse here it'll read whatever's coming in the serial data input and put
5:115 minutes, 11 secondsit on the first output but it does that after shifting what was on that output to the next output so each time a a new clock pulse happens
5:195 minutes, 19 secondswe read a new bit in and shift all the existing bits down to the next output and then that new bit shows up here so after eight clock
5:275 minutes, 27 secondspulses we'll have read eight bits in and we'll have all eight of those bits showing up here in the output of the shift register now in the case of the 74 hd 595 the
5:355 minutes, 35 secondsoutputs of the shift register go into a latch and i guess the idea here is that you could read eight bits in then trigger this latch clock and then all eight bits will immediately
5:445 minutes, 44 secondssort of simultaneously appear on the output here you can also trigger the latch clock for each bit and then you'll just sort of see the same thing showing up on the outputs here
5:525 minutes, 52 secondsso i've got a 74 hc 595 chip here that we can hook our keyboard up to so let's go ahead and do that and of course right now we've got our
6:016 minutes, 1 secondkeyboard broken out like this and i'm going to kind of leave this the way it is but what i'll do is i'll hook up some jumper cables here that will let us connect it directly to
6:096 minutes, 9 secondsthe breadboard a little bit easier and so i'll just use the clips on the probes or whatever to hook up one end of each of these jumper wires to the four
6:186 minutes, 18 secondswires coming out of the keyboard and to keep things simple i'm just going to use the same color wires as what was in that keyboard connector
Chapter 7: Building the circuit
6:266 minutes, 26 secondseven though the colors don't really make any sense because it's you know black for positive 5 volts and ground is orange and then the clock and
6:346 minutes, 34 secondsdata are brown and red so there we go and now we've got um basically these four pins that i can
6:426 minutes, 42 secondshook up to a breadboard very easily so we can start experimenting with this so i will gently move this aside
6:496 minutes, 49 secondsand we can get to work interfacing the keyboard to our breadboard and so now if we look at the pin out for
6:566 minutes, 56 secondsthis we can start hooking some stuff up i'll start with power and connect the power rails of the breadboard together
7:057 minutes, 5 secondsand then power and ground for the chip and then if we look at the other pins on this chip you see we've got
7:137 minutes, 13 secondsall of these cues are outputs so q a b c d e f g h those are the eight outputs
7:207 minutes, 20 secondsso those are all those pins and then a is the input that's the serial data input so that we would connect to the the clock pin
7:297 minutes, 29 secondsor rather the data pin that's the data input so that would be the red pin coming from the keyboard so we could connect that directly to pin
7:367 minutes, 36 seconds14 like this then we have an output enable pin and you know if we always want to see what's coming out of
7:447 minutes, 44 secondsour output we just want to always have that enabled and you can see it's got the little bubble here so output enable is active low
7:517 minutes, 51 secondswhich means we want to tie it to ground in order to enable the output so go ahead and tie that pin to ground then we get our latch clock
7:597 minutes, 59 secondsand our shift clock and the shift clock is you know our clock coming in from you know from our data source so we've got our clock and data coming in from the
8:078 minutes, 7 secondskeyboard and so that shift clock is going to be the clock from the keyboard so we could hook that up to pin 11 and remember the clock is the brown wire
8:168 minutes, 16 secondsso we could hook this brown wire here right up to pin 11 like this although there's one little problem with that which is if you look at the clock
8:248 minutes, 24 secondssignal that we're getting you can see it normally sits here at 5 volts and then the clock pulse is actually going low
8:328 minutes, 32 secondsand so the way that this works is that each bit is clocked on the falling edge of the clock not on the rising edge
8:408 minutes, 40 secondswhereas the shift clock on the 75 hc 595 this is this is going to be shifting on the rising edge and so to convert that falling edge to a rising edge what we
8:488 minutes, 48 secondscould do is actually just invert this this clock signal because if we just run this whole clock signal through an inverter then instead of this being a falling
8:558 minutes, 55 secondsedge it'll be a rising edge and it'll clock at the right time so here i have an inverter this is a 74 hc04 and what we can do is we can take
9:059 minutes, 5 secondsthis clock put it into one of the inputs on the inverter and then run the output of the inverter into the shift clock and then this inverter of course needs its own power
9:139 minutes, 13 secondsand ground connections and so now what we have is we have the data serial data going into pin 14 here and then for the
9:229 minutes, 22 secondsshift clock we're going to have a rising edge at each data pole so we're inverting the falling edge clock to a rising edge clock
9:309 minutes, 30 secondsand so on the rising edge of each clock pulse we'll read this data into the shift register and we'll we'll have some outputs here
9:389 minutes, 38 secondsthen moving on we've got pin 10 here which is the reset pin and you can see here from the diagram that pin 10 has got the little bubble there so it's an active low
Chapter 8: Implementing latch logic
9:469 minutes, 46 secondswhich means if we pull that reset pin low then the shift register will zero out all of the outputs so set all those to zero we don't really want to do that in
9:559 minutes, 55 secondsnormal operations so normally we want this reset to be high so what i'll do is i'll go ahead and tie pin 10 high
10:0210 minutes, 2 secondsso that's almost everything to get the serial data and clock shifting that data in and having it appear over here but of course to get it
10:1010 minutes, 10 secondsout of the chip we also need this latch to uh you know each time you know we change the data coming in here we need this latch to transfer the
10:1910 minutes, 19 secondsoutput of the shift register to the actual output of the chip and to do that there's this latch clock and you know what we could do is we just tie
10:2710 minutes, 27 secondsthe latch clock and the shift clock together so that would just look something like this where we just connect both the latch clock and the shift clock to the same
10:3510 minutes, 35 secondsclock pin so that every time a new data bit comes in it'll shift it in the shift register and then it'll also trigger the latch
10:4310 minutes, 43 secondsto copy that data to the output here so we're just tying those two clocks together now there is going to be actually a problem with this which is
10:5110 minutes, 51 secondsthat we don't really want those to happen at the same time because if we shift the data in and at the exact same time take whatever
10:5910 minutes, 59 secondsis on the output here and shift it to the output here we could get into a situation where the new data hasn't actually populated or propagated i guess through
11:0711 minutes, 7 secondsthe shift register and appeared here before this latch is taking whatever output is there whether it's been updated or not and copying it and latching it in on the
11:1611 minutes, 16 secondsoutput here so ideally what we want is we want this latch clock to happen a little bit after the shift clock so we want the shift clock coming in
11:2511 minutes, 25 secondsto read that data put it out on the output of the shift register and then just just a little a moment later we want the latch clock to then
11:3211 minutes, 32 secondsyou know once this data stabilized copy it to our outputs here so tying them together we won't get that delay
Chapter 9: Adding display LEDs
11:4011 minutes, 40 secondsbut one way to get the delay is just to run it through a couple extra gates and you know we've got this inverter here so if we take that signal that's coming out
11:4811 minutes, 48 secondsand run it through two more inverters it'll invert it and then invert it back again which won't change the signal at all but because the inverters have a little bit
11:5611 minutes, 56 secondsof a propagation delay it'll add just enough delay and and it may only be a few dozen nanoseconds but it's enough
12:0412 minutes, 4 secondsso that it's a little bit of a delay so what i'll do is i'll take the output of the first of this inverter here so basically the same
12:1112 minutes, 11 secondsclock signal and run it into the input of this next inverter then i'll take the output of that next inverter
12:1912 minutes, 19 secondsand run that into the input of a third inverter so we've got the original clock signal coming in we're inverting it
12:2812 minutes, 28 secondsto get a rising edge clock for our our shift clock then we're inverting that clock and inverting it again to get an output that's going to come
12:3612 minutes, 36 secondsout over here which is going to be basically the same as this but very slightly delayed and now what we can do is we can take that output and run it over to the latch clock so
12:4512 minutes, 45 secondswe've got the original clock coming in from the keyboard we're inverting that to get a clock that's a rising edge for each bit and that's our our shift clock then we're inverting it two more
12:5412 minutes, 54 secondstimes to get what is essentially the same rising edge clock but very slightly delayed and using that as our latch clock
13:0213 minutes, 2 secondsthat way the data will be shifted in it'll come out over here and then just a moment later it'll get latched out and show up on the outputs here
13:1013 minutes, 10 secondshopefully that makes sense so now if we want to actually see what's coming out of those outputs we can connect up some leds
13:1813 minutes, 18 secondsso we'll add a bunch of leds here to the breadboard that we can use to look at the outputs and then i'll connect the cathodes of each led to
13:2613 minutes, 26 secondsground through 220 ohm current limiting resistors there we go and so now we can connect the outputs of the the latch here
13:3513 minutes, 35 secondsup to this side of the leds and we would see what the latch is outputting but there's one little issue with this plan which is if we look at this latch
13:4313 minutes, 43 secondsit's a it's got eight bits and i've got eight leds here and that's all good and you would sort of expect you know if you hit a key there's some 8-bit code that it's going to spit out
13:5113 minutes, 51 secondsbut some of you might have noticed there's actually more than 8 bits here in fact if we count the clock pulses we've got 1 2 3 4
Chapter 10: Cascading shift registers
13:5813 minutes, 58 seconds5 6 7 8 9 10 11. so we've got 11 clock pulses which suggests you know we could you know read 11 different bits out of
14:0614 minutes, 6 secondsthis and that's you know sort of regardless of what key you press you're always getting it looks like the same 11 clock pulses
14:1414 minutes, 14 secondswith just you know different data for each key and so the 74 hd595 has only got eight bits but fortunately it also has the serial data output
14:2214 minutes, 22 secondswhich is really just taking that last bit and allowing you to feed it into the input of another 74 hc 595 so you can
14:3014 minutes, 30 secondscascade these so that as bits shift through here as they kind of shift and fall out the the last bit here
14:3714 minutes, 37 secondsyou can then feed them in to another one of these and they and they continue to to populate so you can string as many of these together as you want depending on how many bits
14:4514 minutes, 45 secondsyou um you want to keep track of so since we want to keep track of more than eight bits we want to keep track of 11 bits in this case
14:5314 minutes, 53 secondsi can add another 74 hc 595 and connect it up the same way so i'll connect up power and ground
15:0015 minutesand i'll pull the output enable low it's an active low so the output will be enabled i'll pull the reset pin high because that's also active low so high will mean
15:0815 minutes, 8 secondsit's not being reset and then what i want to do is i want to take the serial data output pin 9 of the first chip and hook that into the
15:1615 minutes, 16 secondsserial data input or pin 14 of the second chip so pin 9 of the first chip into pin 14 of the second chip is right there so we've got the output
15:2415 minutes, 24 secondsof 1 going into the input of the next one and so now we've got cascaded shift registers the only other thing we need to do is hook the clocks up so
15:3115 minutes, 31 secondsi'll hook up the shift register clock and it's just going to be the same clock because it's all everything's being clocked at the same time
15:4015 minutes, 40 secondsbecause as as each bit is shifted through we're shifting them all through all 16 now of the bits that we've got at the same time and then same thing with the latch clock
15:4815 minutes, 48 secondsi'll just hook those together and so now we're able to read in and store 16 bits if we want to but we really only want 11 so we'll just
15:5715 minutes, 57 secondsuse the first 11 and just ignore the others so let's go ahead and hook those outputs up to the leds although actually we'll need a
Chapter 11: Final circuit assembly
16:0416 minutes, 4 secondscouple more leds so let me add a few more leds here so we have 11 leds and i'm using different colors for these
16:1216 minutes, 12 secondslast three leds and i'll explain why in a little bit but in any event now we've got 11 leds so we can track all 11 bits that the keyboard is sending
16:2016 minutes, 20 secondsand of course i'll add those 220 ohm current limiting resistors to each of those leds and so now we just need to hook the outputs up to the leds
16:2816 minutes, 28 secondsand the first output is here on pin 15 it's qa and then the next seven are on pins one through seven
16:3516 minutes, 35 secondsso there's bit one two three four five
16:4216 minutes, 42 secondssix seven and eight so those are the first eight bits and then we've got three more
16:4916 minutes, 49 secondscoming off the second chip so we'll do bit number nine is right there
16:5616 minutes, 56 secondsten and eleven and then i'll uh you know just go ahead and tidy some of this up a little bit
17:0417 minutes, 4 secondsand you know there we go okay so let's go ahead and power this up and test it out and remember we've got this
17:1217 minutes, 12 secondsfive volt power coming in that we're using to power the keyboard and so the you know ground is connected back around here to
17:2017 minutes, 20 secondsthe orange wire and five volts is connected around here to the black wire and so we can use that orange and black
17:2717 minutes, 27 secondshere to power our circuit as well so again let's see orange is ground and then black is 5 volts so we'll
17:3517 minutes, 35 secondsconnect that there now we should be powering our circuit with the same power supply that we're using for the keyboard
Chapter 12: Understanding PS/2 protocol
17:4117 minutes, 41 secondsand if we press some keys we see some lights showing up here and depending on which key we press we get a different
17:4917 minutes, 49 secondscode and you can look up online a list of keyboard scan codes and you'll find some table that looks something like this
17:5617 minutes, 56 secondswhere for each key it has a hexadecimal scan code and we can use that to decode what key was pressed so in this case
18:0318 minutes, 3 secondsif we just look at the green leds for now this binary one one zero one one one one zero converts to
18:1118 minutes, 11 secondswould it be two e in hex and if we find 2e in hex we can see that's the scan code for
18:1918 minutes, 19 secondsthe 5 key so that means that the last key i pressed was probably 5.
18:2418 minutes, 24 secondsbut if i press a different key like let's say i press 1 we should see a scan code of one six and sure enough that's a one and a six
18:3318 minutes, 33 secondsso that makes sense the keyboard is giving us eight bits of data and those eight bits of data convert into a key that was pressed but what are these these other bits you
18:4118 minutes, 41 secondsknow why do we have 11 bits here instead of just the the eight that it seems like we need well that has to do with the protocol that the keyboard uses for error detection
18:4918 minutes, 49 secondsand the way it works is that for every code that the keyboard spits out the first bit is actually always a zero so if you think about the order that the
18:5718 minutes, 57 secondsbits are coming out here uh we've got a zero zero one one zero one and then a bunch of zeros and
19:0419 minutes, 4 secondsthen the last bit is a one and if we compare that to what we've got here this would be the first bit so zero
19:1019 minutes, 10 secondszero one one zero one a bunch of zeros and then the last bit is a one remember the first bit is getting pushed
19:1719 minutes, 17 secondsall the way to the end through the shift register by the time the last bit arrives so the first bit is is over here on the right so that first bit is is actually always going to be a zero
19:2619 minutes, 26 secondsthat's just baked into the protocol that the keyboard uses and that's called a start bit so there's always a start bit and it's always zero
19:3419 minutes, 34 secondsfollowed by the eight data bits followed by a parity bit and then a stop bit and the stop bit is always one so anytime we get a code from
19:4319 minutes, 43 secondsthe keyboard we're always going to see this first bit over here on the right is going to be zero and the last bit that comes out of the keyboard which is here on the left
19:5019 minutes, 50 secondsis always going to be a one and if that's ever not the case then that means that there was some kind of problem with the data that we got from the keyboard so either we're not
19:5719 minutes, 57 secondssynchronized with uh you know the 11 bits we're showing here aren't uh aren't you know a valid packet of 11 bits coming from the keyboard or you know some some other problem so
20:0620 minutes, 6 secondsthat's a good sanity check to make sure that we're actually getting valid data from the keyboard is to make sure that the start bit and stop bit are set correctly and then the yellow led here the the bit
20:1420 minutes, 14 secondsthat comes directly after the data that is a parity bit and the keyboard uses odd parity which means if you include the parity bit and the eight data bits there should
20:2320 minutes, 23 secondsalways be an odd number of those bits that are one so in this case we've got one two three of them that are ones three is odd so that's correct if i press a different key like two in this
20:3220 minutes, 32 secondscase the scan code for that is 1e and so that's what we see 1e but in that case there are 4 bits set 1 2 3 4.
20:3920 minutes, 39 secondsso in order to make odd parity the parity bit is set so that way there are 5 bits set and 5 of course is odd and so as long as there are an odd number of bits set between
20:4820 minutes, 48 secondsthe data bits and the parity bit then we know that something's correct and that way we can detect you know if there's a single bit that's off then the parity check will fail and we
20:5520 minutes, 55 secondsknow that again something has been corrupted and if you want to learn more about parity i've got several other videos you can check out on my channel that talk about parity in much more
21:0421 minutes, 4 secondsdetail but basically as long as the start bit is zero the stop bit is one and the parity checks out is odd parity then as far as we can tell we've got
21:1121 minutes, 11 secondsvalid data here and we should interpret this as one of these scan codes at this point you know if we don't care about error detection we could interface this to
Chapter 13: Buffering scan codes
21:1921 minutes, 19 secondsa computer just by taking these eight bits feeding them into eight input bits on our interface adapter here and then any program that we had running
21:2721 minutes, 27 secondson the computer could just read uh from that input port whenever it wanted to it would get and it would you know get these eight bits and it would just read in the scan
21:3421 minutes, 34 secondscode of the last key that was pressed and so that would give us some sort of rudimentary keyboard interface i guess but these scan codes are a little bit
21:4221 minutes, 42 secondsmore complicated than just telling you the last key that was pressed so you can't just necessarily assume that you're always going to have this 8-bit value that distinguishes a single key
21:5121 minutes, 51 secondsfor example if you just look at this list of scan codes you can see some of them aren't 8 bits some of these are actually 16 bits so
21:5821 minutes, 58 secondsyou know for example the home key is e06c so if we go ahead and press home
22:0422 minutes, 4 secondswhat we're seeing here is 6c so we're seeing the last 8 bits but we're not seeing this this e0 part
22:1322 minutes, 13 secondsand that's because it's it's happening it's just happening so quickly that we're getting the next byte coming through here so if we actually zoom out a bit and hit home
22:2122 minutes, 21 secondsyou can see there's now a second byte that's happening here and so if we wanted to capture that here we would need more than just the 11 bits that we've got in our shift register we
22:3022 minutes, 30 secondswould need 22 bits if we wanted to store two of those little data packets well that's no problem we can just make another shift register in fact i happen to have one right here
22:3822 minutes, 38 secondsso let me hook this up and get everything connected and so this is just a carbon copy of what i've got here already
22:4722 minutes, 47 secondsand there we go and for this to work we'll want the clocks connected so go ahead and connect the latch clock as well as the shift register clock and
22:5622 minutes, 56 secondsthen of course for the top one here the data input is coming from the keyboard but for this next one the data input we actually want to just come out of the 11th bit
23:0423 minutes, 4 secondsof this top one and use that as the input to the second one so that whatever sort of as we shift things in whatever falls out the end here
23:1123 minutes, 11 secondswill get shifted in down here and continue to be stored so we'll go from the 11th bit of our
23:1823 minutes, 18 secondsshift register on the top here and connect that to the input of the second shift register on the bottom and so now if i push home and i'm going
23:2623 minutes, 26 secondsto hold it down we see e0 on the bottom and then
23:3223 minutes, 32 seconds6c on the top so that's the e06c that matches what we should see for home
23:4123 minutes, 41 secondsbut you'll notice that when i let go of home i get f0 6c so there's actually even more going on here
23:4823 minutes, 48 secondsin fact if we zoom out further when i press home you see there's actually three data packets
23:5623 minutes, 56 secondsso when i press home there are two data packets and when i release it there are three
24:0424 minutes, 4 secondsyou know home is one of these strange keys that has the 16-bit scan code how about some other keys like a you know just normal single byte scan code
Chapter 14: Key press and release
24:1124 minutes, 11 secondswhat does that do when i press a i get a single byte when i release a i get two bytes so it looks like the keyboard is using an
24:1924 minutes, 19 secondsextra scan code to tell us about the key being released which makes sense that seems like something you'd want the keyboard to tell you
24:2624 minutes, 26 secondsin fact the way it works is when you press the key so here i'm pressing a and holding it down and you see we get
24:3324 minutes, 33 secondsthis is uh say one c which we look at the codes here a is one c so we're getting that one c
24:4124 minutes, 41 secondsand you see it's flashing and that's because i'm holding the key down and so every i don't know 100 milliseconds or whatever it's actually resending this
24:4824 minutes, 48 secondscode which is how a keyboard works right if you hold down a key it repeats so it's repeating that code and then when i release it
24:5624 minutes, 56 secondsi get this f0 1c and so f0 is this special scan code that means whatever is following it
25:0425 minutes, 4 secondsis being released so when i see f01c it's saying the the key is being released and that key is a so the a key was
25:1125 minutes, 11 secondsjust released and then something similar is happening with these you know things like home these 16 bit ones the difference here is that the e0
25:2025 minutes, 20 secondsprefix indicates that this is a i guess what they call an extended scan code and so when we press home for example
25:2925 minutes, 29 secondswe get the e0 followed by 6c and then when we release home we actually get an e0 we're not seeing
25:3625 minutes, 36 secondsfollowed by an f0 to say releasing and then the 6c so essentially the release code for for home is e0 to
25:4425 minutes, 44 secondssay that it's an extended scan code followed by the f0 to say it's being released and then the 6c and of course if we actually want to see
25:5225 minutes, 52 secondsthat we would need to add more registers which you know we can do i've got another one here so let me hook it up as the next in sequence here
26:0126 minutes, 1 secondand of course i'll connect up the latch clock and the shift register clock as well as connect the output of the 11th bit in the second register
26:0826 minutes, 8 secondsto the input of the third register so now if we press home when i release it you see the e0 then the f0
Chapter 15: Demonstrating the buffer
26:1526 minutes, 15 secondsand then the 6c so when i press home and when i'm holding it the key code that's repeating is the the
26:2226 minutes, 22 secondse06c when i release i get e0 f06c so that's the release code whereas you know a normal key like a
26:3226 minutes, 32 secondswhen you press it you just see the code repeating for a because i'm holding it down and then when i release
26:3926 minutes, 39 secondsyou'll see the f0 followed by the the code for a again to say that the a key was released so here you see the a key was pressed
26:4626 minutes, 46 secondsand then it says we're now releasing the a key so that's sort of how to interpret it and so you can see we're kind of keeping a history of all of the scan codes coming in
26:5526 minutes, 55 secondsand you know in principle we could keep adding shift registers to uh to be able to store as many scan codes or sort of buffer if you will as many scan codes as as we
27:0427 minutes, 4 secondswant and so that's pretty much what i did just keep building until i got bored and so you can see i've got about eight of them here at least as far as you know
27:1227 minutes, 12 secondsand this is actually pretty cool for being able to see how the keyboard works because i can just type something like abc and we can see all the scan codes coming
27:2127 minutes, 21 secondsin so this is where i release the a this is where i type the b and release the b type the c and release the c so one
27:2927 minutes, 29 secondsinteresting thing would be to look at like uh typing a capital letter like if i want to type a capital a the way the keyboard sends that to the
27:3727 minutes, 37 secondscomputer is literally telling you we're pressing shift we're pressing a we're releasing a
27:4627 minutes, 46 secondsand we're releasing shift so the keyboard doesn't really have a notion of a capital a or lowercase a it just has a notion of the shift button
27:5427 minutes, 54 secondsand an a button and it's up to whatever the keyboard is interfaced to to to work out what that actually means and then as i mentioned some of these
28:0228 minutes, 2 secondskeys have extended scan codes so you know home we were looking at before is e06c
28:0828 minutes, 8 secondsso if i press and release home here's where i press it e06c and then here's where i release it you
28:1628 minutes, 16 secondshave the e0 and then the f0 to mean release 6c so and overall there isn't much rhyme or
28:2328 minutes, 23 secondsreason to these scan codes and the and the keys that they correspond to at least not that i can make sense of but one thing that sort of makes sense
28:3028 minutes, 30 secondsis that home if we look at that again it's a extended e0 6c and if you look at what 6c is by itself
28:3728 minutes, 37 secondsit's 7 but this is the 7 on the number pad not 7 along the top which is 3d
28:4528 minutes, 45 secondsand if you look at 7 on the number pad that's also the same as home with num lock off so it sort of makes sense that you'd have the same code for this home
28:5228 minutes, 52 secondskey versus that home key but this would be extended but i have to say overall the scan codes don't make a ton of sense why they're assigned what they are i'm
29:0029 minutessure there's some reason and maybe someone in the comments will know more about that but of course whether this key is home or seven depends on whether numlock is active and
29:0829 minutes, 8 secondsyou can see if i just press numlock it's got a code of 77 and so it's just like any other key and it would be up to again whatever's interface to this
29:1629 minutes, 16 secondskeyboard to know whether num lock is active or not and i won't get into it in this video but there is a way this this interface with the keyboard is bidirectional so
29:2429 minutes, 24 secondsthere's a way to send codes to the keyboard as well and that's how you would do things like turn the num lock light on or off because the keyboard doesn't actually
29:3229 minutes, 32 secondstrack that internally and then i don't know a couple other interesting things there are a couple of keys the pause key and the print screen key
29:4029 minutes, 40 secondshave a very bizarre behavior the pause key has this make code and no break code so this make code it spits out eight bytes whenever you
29:4929 minutes, 49 secondspress the pause key so as soon as i press this pause key all eight of those bytes pop in and there's no break code so if you
29:5729 minutes, 57 secondspress pause you get those eight bytes when i release pause nothing happens so that's kind of interesting that that behaves that way
30:0430 minutes, 4 secondsprint screen on the other hand has this 32-bit make code and then a 48-bit break code so when i press print screen
30:1330 minutes, 13 secondsit's going to give us those four bytes over and over and when i release it we get six bytes and i don't know why that is i'm sure
30:2130 minutes, 21 secondsthere's some historical reason but that's uh that's how print screen works but at any rate it may seem excessive to uh build all of this just to interface
Chapter 16: Interface design options
30:3030 minutes, 30 secondswith a keyboard but you know honestly it's actually not that crazy i mean certainly it's crazy to have leds on everything
30:3730 minutes, 37 secondsum you know because i've got 88 leds but those 88 leds really just represent 88 bits of memory and 88 bits of memory it's just 11 bytes
30:4630 minutes, 46 secondsof memory and 11 bytes of memory is not that crazy and a shift register so at least in principle a design like this is not that crazy for a keyboard
30:5430 minutes, 54 secondsinterface in fact you can imagine if you were interfacing it to a computer like this that you would have some i o space defined for the keyboard
31:0231 minutes, 2 secondsand there might be a series of addresses it could be eight addresses like this or could be more perhaps and the cpu you could just read from those addresses off the bus and have
31:1031 minutes, 10 secondsaccess to the the buffer of the latest uh keyboard scan codes and of course then it would be up to the cpu to make sense of them
31:1931 minutes, 19 secondsbut that's not a crazy design you could imagine other designs for example instead of buffering you know a whole bunch of scan codes you could have
31:2731 minutes, 27 secondseach scan code cause an interrupt on the cpu and then the cpu goes into an interrupt handler that reads that scan code hopefully right away before the keyboard sends
31:3531 minutes, 35 secondsanother one but you could probably do that another alternative might be something more sophisticated where you have a maybe a microcontroller or something that's directly interfacing with the
31:4331 minutes, 43 secondsserial interface from the keyboard and doing a little bit more than just putting putting out raw scan codes and feeding those to the cpu because you'll notice that these scan
31:5131 minutes, 51 secondscodes don't really have any rhyme or reason as far as i can tell you know scan code 1 is f9 scan code 3 is f5
31:5831 minutes, 58 secondsscan code 4 is f3 like they're not in any particular order and certainly the letters and numbers and things don't map to ascii codes or anything that you would
32:0632 minutes, 6 secondsnormally see used in a computer so it might make sense to have some little microcontroller or something that has a little bit more intelligence to be
32:1432 minutes, 14 secondsable to map from scan code to say an ascii code and keep track of whether the shift key is held down at the moment or things like that so i guess all of
32:2332 minutes, 23 secondsthat's to say that there are lots of different ways you could go about building a keyboard interface and i'd be interested in hearing what you guys think is maybe the best way to build an
32:3132 minutes, 31 secondsinterface for something simple like this so let me know what you think and remember if you want to build your own 6502 based computer minus the ridiculous
32:3832 minutes, 38 secondskeyboard interface here i've got kits over at my website eater.net 6502 go check that out and as always thanks to all my patrons