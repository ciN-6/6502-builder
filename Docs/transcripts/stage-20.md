Chapter 1: Introduction to Serial
0:000 secondsin a previous video we looked at the rs-232 serial interface standard and hooked a Serial terminal up to my breadboard 6502 computer
0:077 secondsone of the challenges of the rs232 standard is the voltage levels required you know binary 0 and 1 are represented with positive and negative 10 volts or
0:1616 secondsso whereas the rest of the computer uses 5 volts for signaling so zero or five volts now in the previous video I was able to get the computer to receive data
0:2424 secondsby hooking that plus or minus 10 volt signal to the gate of a mosfet which then switches on and off between 5 volts
0:3131 secondsand zero volts but that only works in One Direction and indeed it does work you know I can type into a terminal program and the computer
0:3838 secondsreceives what I type but to be useful I want a full bi-directional serial interface that will let us truly interact with the computer so that's what I'm going to
0:4747 secondsbuild and if you're interested in following along with this starting with the release of this video I'm selling a brand new add-on kit with all the components that you'll need to add a
0:5454 secondsSerial interface to your 6502 breadboard computer and if you don't already happen to have your own 6502 breadboard computer well still selling those kits too so check
1:031 minute, 3 secondsout either.net 6502 for more details on both kits I mentioned the challenge we have is the computer only has a 5 volt Supply but we
Chapter 2: The MAX232 chip
1:111 minute, 11 secondsneed to generate this positive and negative 10 volts or so in order to transmit via rs-232 well in my last video I talked about how a charge pump is this clever circuit
1:191 minute, 19 secondsthat can double a voltage by using some capacitors and clever switching basically if you have a voltage source like this nine volt battery you'd want to double the voltage you could charge a
1:281 minute, 28 secondscapacitor to 9 volts then put that capacitor in series with the 9 volt battery to get 18 volts and it's a little more involved than that but so check out that previous video for more
1:361 minute, 36 secondsdetails but you can also use the same principle to generate a negative voltage roughly speaking you can charge the capacitor just like this so now this
1:431 minute, 43 secondscapacitor is charged to 9 volts then through some clever switching we flip the capacitor around and now it's negative 9 volts but the good news for
1:511 minute, 51 secondsus is that we don't actually have to build any charge pumps from scratch there's a very convenient chip specifically designed for interfacing
1:581 minute, 58 secondsbetween rs-232 and normal 5 volt logic signals and that's this the max 232 so here's the data sheet for the max 232
2:062 minutes, 6 secondsand you can see it says it's a dual driver receiver that includes a capacitive voltage generator to supply tia-232 voltage levels from a single 5
2:152 minutes, 15 secondsvolt Supply It also says it operates from a single 5 volt power supply with one microfarad charge pump capacitors
2:232 minutes, 23 secondsso that tells us it's implementing a charge pump circuit like I talked about and the operation is pretty simple got a t in pin here for transmitting and then
2:302 minutes, 30 seconds0 to 5 volts here is converted to a larger negative or positive voltage over here and then going the other way you've got
2:372 minutes, 37 secondsan r in for receive coming from the rs232 interface that's either going to be that positive or negative 10 volts or whatever that voltage level is that gets
2:452 minutes, 45 secondsconverted to a zero or five volt signal here and it says it meets or exceeds the tia-232 standards so let's take a look
Chapter 3: RS-232 specifications
2:532 minutes, 53 secondsat the you know eia 232 standard now I've been saying it's you know plus or minus 10 volts but if we actually look at the standard it says it's really
3:013 minutes, 1 secondit's more positive than 3 volts or more negative than -3 volts so positive voltage indicates a zero a negative voltage indicates a one but it also says
3:103 minutes, 10 secondsdown here that shall not exceed 25 volts in magnitude so anywhere from you know positive 3
3:163 minutes, 16 secondsvolts to 25 volts is a zero and anywhere from negative 3 volts down to negative 25 volts is a one
3:243 minutes, 24 secondsnow if we look back at the max 232 data sheet it shows that it will typically generate something like 7 volts or negative 7
3:313 minutes, 31 secondsvolts which will work because that's you know within that range and it guarantees a minimum of at least 5 volts for the positive voltage or at least as negative
3:393 minutes, 39 secondsas negative 5 volts so that does indeed meet or exceed the tia232 spec and then for the receiver
3:473 minutes, 47 secondsthe threshold for a high voltage is uh you know typically above 1.7 volts or or at worst case above 2.4 volts and the
3:563 minutes, 56 secondsthreshold for a negative voltage is below you know typically 1.2 volts or worst case below uh 0.8 volts anywhere
4:034 minutes, 3 secondsbelow 0.8 volts so that's actually very permissive and this actually characterizes a general robustness principle in engineering sometimes
4:104 minutes, 10 secondscalled postal's law after John postal who is involved in creating a lot of the early internet protocols and in the
4:164 minutes, 16 secondsoriginal protocol for spec for TCP he lays out this robustness principle that says that implementation should
4:244 minutes, 24 secondsfollow a general principle of robustness be conservative in what you do be liberal in what you accept from others
4:334 minutes, 33 secondsand so that's what's going on here you know the spec says plus or minus three volts anything above 3 volts is considered high anything below minus 3
4:414 minutes, 41 secondsvolts is considered low anything between is undefined by the spec well when it's transmitting the max 232 guarantees at least plus or minus 5
4:494 minutes, 49 secondsvolts so it's being conservative staying well outside this undefined area here in the middle but when it's receiving it considers
4:574 minutes, 57 secondsanything above 2.4 volts to be high and anything below 0.8 volts to be low which makes it very liberal in what it accepts
5:055 minutes, 5 secondsand it's generally considered to be a good engineering practice to be conservative in what you send like this staying outside of that undefined area and liberal in what you accept you know
5:135 minutes, 13 secondsallowing things that are maybe just inside the line there but this can be gamed there are bad rs-232 implementations out there that take
5:225 minutes, 22 secondsadvantage of this you know they figure that well if other implementations are liberal in what they accept like this well then maybe we can get away with
5:295 minutes, 29 secondsfive volts being considered high and zero volts being considered low even though that's not what the spec allows and so you end up with cheap
5:375 minutes, 37 secondsproducts out there that sort of work a lot of the time but aren't really all that reliable because they tried to save a buck by hoping whatever you plug into them will be permissive enough but we're
5:465 minutes, 46 secondsnot going to do that and as you can see the max 232 chip will give us a good robust rs-232 interface so let's see what it takes to hook up
Chapter 4: Wiring the MAX232
5:535 minutes, 53 secondsthe max 232. I'll stick it in the breadboard here and if we look at the pin out for it you can see it's pretty straightforward
6:006 minutesso it's got power and ground so we'll go ahead and hook those up power goes to pin 16 ground goes to pin 15 and that's just a 5 volt power supply because
6:096 minutes, 9 secondsthat's the whole point we Supply this with 5 volts and it generates the plus and minus seven volts or so and it uses a charge pump circuit to do that but the
6:166 minutes, 16 secondschip itself just has the oscillator for generating the the pulses as well as the diodes for the charge pump you actually need to supply your own external
6:256 minutes, 25 secondscapacitors um so it says we need one microfarad charge pump capacitors and a bunch of these pins here are for connecting those
6:326 minutes, 32 secondscapacitors so you pretty much just kind of follow what the data sheet says in terms of how to hook up the capacitors so we've got a C1 capacitor which connects between pins
6:416 minutes, 41 secondsone and three there's C2 between pins four and five and then there's the charge pump storage capacitor so there's
6:486 minutes, 48 secondsone for the positive voltage which goes on pin two from pin two to ground and then there's a charge pump negative or
6:556 minutes, 55 secondsnegative charge pump storage capacitor and that goes on pin six so between pin six and ground so those are all the
7:037 minutes, 3 secondscapacitors you need and the operation is pretty straightforward right at this point we've got our transmit and receive so transmit in transmit out receive in
7:117 minutes, 11 secondsreceive out going to and from the rs-232 interface and our logic levels here and there's actually two uh pairs sorry if
7:207 minutes, 20 secondsit's a dual driver receiver so there's a two transmits two receives and so you can see T1 in and out R1 in and out for
7:277 minutes, 27 secondsboth T1 and T2 in and out and so probably the easiest first thing to do here is I've already got uh Steve hooked
7:357 minutes, 35 secondsup here so let's just start by moving that over to the max 232 so we'll basically just be using this part of it the receive in and then receive out
7:437 minutes, 43 secondsso receive in is coming from the rs-232 interface and R1 in is pin 13. so let's
7:507 minutes, 50 secondshook that up to pin 13 right there and then R1 out is pin 12.
7:577 minutes, 57 secondsso we hook pin 12 up to our personal interface adapter here and now we've basically just replaced
8:048 minutes, 4 secondsthis mosfet circuit with the max 232 so it'll convert the positive and negative voltages of the rs-232 signal here into
8:128 minutes, 12 seconds0 to 5 volt logic signals we can get rid of the rest of this stuff so let's actually try that out the functionality should be no different than what we had
8:198 minutes, 19 secondsbefore so if I reset this and start typing something into my terminal look at that it works just like before but of course that wasn't the hard part
Chapter 5: Transmitting data
8:288 minutes, 28 secondsthe receive wasn't the hard part as you saw we were able to do that with just a simple mosfet the whole charge pump thing comes into effect when we're trying to transmit but that too should
8:368 minutes, 36 secondsbe pretty straightforward we just take a logic level off of our versatile interface adapter go into the transmit in on you know one of these and then
8:448 minutes, 44 secondstransmit out goes out to the transmit pin on our rs-232 so transmit data is pin 2 on the rs-232
8:528 minutes, 52 secondsinterface connect a wire to pin two so this is our transmit data coming from the rs-232 interface
9:019 minutes, 1 secondand of course it's called transmit because the dce in this case the 6502 is doing the transmitting and that's going to go to the T1 out
9:109 minutes, 10 secondsso that's this pin here all right so that's T1 that's T out T1
9:179 minutes, 17 secondsout in this case going to the rs232 and then T in is going to come from our versatile interface adapter so T1 in is
9:259 minutes, 25 secondspin 11 and we'll just connect that to a pin here that we can use for transmitting and so with the max 232 chip
9:329 minutes, 32 secondsthe interface to rs232 is really just that simple we've got two logic level data lines here transmit and receive and this chip does all of the level shifting
9:419 minutes, 41 secondsand everything we need to drive the rs-232 and as you can see we can receive data on the computer but in order to transmit we've got to write some code so
9:489 minutes, 48 secondslet's go ahead and do that so here's what we've already got from last time for receiving so we start out by sitting in a loop here waiting for a start bit then we Loop through eight
9:579 minutes, 57 secondsbits uh rotating each bit into the a register once we've got it we print out whatever we've got in that a register and then loop back up here to receive
10:0610 minutes, 6 secondsanother byte and then you know once we receive that start bit you know we have to be very careful to read each data bit at exactly the right time because the sender is sending data at 9 600 bits per
10:1410 minutes, 14 secondssecond and that's why we have this bit delay routine that we're calling before reading each bit and so 9 600 bits per second means one bit approximately every
10:2210 minutes, 22 seconds104 milliseconds so in the previous video we figured out with you know everything else we're doing here in this bit delay routine we basically need to
10:2910 minutes, 29 secondssit in this little Loop 13 times to get it so it takes exactly 104 milliseconds between when we read each bit
Chapter 6: Writing the code
10:3710 minutes, 37 secondsand when we transmit we're gonna have to do something very similar except of course instead of reading bits we're writing them so we've got the transmit pin hooked up to this pin here
10:4610 minutes, 46 secondswhich is the first bit of Port A so the first thing we can do is set it High by putting a 1 in the a register and writing the a register to Port A setting
10:5410 minutes, 54 secondsit to one will output 5 volts on that pin which the max 232 will translate into negative 7 volts or so and the negative voltage is the idle state for
11:0211 minutes, 2 secondsrs-232 so we want to initialize it like that now to actually send a character we need to flip that pin on and off for each bit and to do that I'm going to use
11:1011 minutes, 10 secondsthe trb and TSB instructions trb is test and reset bit and TSB is test and set bit and if you look at TSB what it does
11:1911 minutes, 19 secondsis take the a register or it with with whatever's in some memory location and then put the result back into that memory location now you know memory
11:2711 minutes, 27 secondslocation could be anything that's addressable by the processor it doesn't actually have to be in Ram so I'm going to do this with port a so if I load a 1 into the a register and then do test and
11:3611 minutes, 36 secondsset bit port a let's look at what that does also we've put a 1 into the a register which is just going to be all zeros and a one and then port a is you
11:4511 minutes, 45 secondsknow this port here and we're only interested in this last bit here um which you know is the least significant bit it's all the way on the left here physically
11:5311 minutes, 53 secondsum it's this bit here the other uh parts or the other bits in Port A we could be using for something else we don't really want to disturb those so the TSB command
12:0112 minutes, 1 secondwhat it does is it takes whatever's in the a register which is just that one bit it ORS it with port a so you know zero or something is just going to be
12:0912 minutes, 9 secondsthat something so 0 or 1 is a one zero or zero is a zero so it doesn't change any of these bits that are zero and then the one
12:1712 minutes, 17 secondsor with anything is going to be a one right one or zero is a one one or one is a one so either way that's a one so what it does is it takes whatever's in the
12:2512 minutes, 25 secondsfirst seven bits of of Port A leaves those alone and then sets the last bit to one and then writes that out to Port A which has the effect of you know whatever this uh
12:3312 minutes, 33 secondsport a was it flips that last bit on whether it was on or off it's now going to be on so that sets this bit on If instead we do test and reset bit port
12:4212 minutes, 42 secondsa let's see what that does so test and reset bid or trb takes whatever's in the a register it inverts it that's the little squiggly
12:5012 minutes, 50 secondsand then it ends it with what's in that memory location that we give and like port a in our case and then it puts the result into port a so if we look at that
12:5812 minutes, 58 secondswe've still got that one in the a register and then port a we say well we don't really care we don't want to do anything with the first seven bits and
13:0513 minutes, 5 secondsthen the last bit we want to flip so we invert a so instead of 0 0 1 we get all ones followed by a zero and then we
13:1313 minutes, 13 secondsand those two so anything and one is just going to be what we started with right one and one gives you one zero and one gives you zero so we don't touch the
13:2113 minutes, 21 secondsfirst seven bits but the last bit because we've inverted a we're now ending that whatever's that that bit is currently set to we're ending it with
13:3013 minutes, 30 secondszero so that's always going to give us zero so the trb is going to set that bit to zero so we've got test and set bit which sets
13:3913 minutes, 39 secondsthe bit on and test and reset bit which resets the bit to off or zero and so that makes it very easy to toggle the transmit pin as needed you know these
13:4713 minutes, 47 secondsare newer instructions that weren't in the original 6502 but they're very handy and actually send a character we're already using the a register here for this bit mask so let's put the character
13:5613 minutes, 56 secondsto send in memory somewhere we'll send uh I don't know an asterisk let's say and then put that into address zero two
14:0414 minutes, 4 secondszero zero hex which is just somewhere in Ram that I'm picking arbitrarily then to start sending the character we need to start with the start bit which means coming out of the idle state where we
14:1314 minutes, 13 secondswere you know holding the transmit pane high and instead bring It Low so we'll use the test and reset bit which will set that low and then after
14:2114 minutes, 21 secondssetting the start bit we need to Loop through all eight bits of the character so let me Define a loop here so we'll use the X register to count
14:2914 minutes, 29 secondsdown from eight then we'll decrement X each time through
14:3614 minutes, 36 secondsthe loop then Branch not equal so if x isn't zero yet then loop back up to the top of our Loop which will label as right bid
14:4314 minutes, 43 secondsso now whatever we put in here will happen eight times and then as for what we put in here remember we have to make sure that we
14:5014 minutes, 50 secondstransmit each bit 104 milliseconds apart in order to be sending data at 9 600 bits per second so we need to make sure that whatever we
14:5814 minutes, 58 secondsput in here this Loop takes you know 104 milliseconds and the content shouldn't be too different from our byte receiving Loop down here except of course we're
15:0615 minutes, 6 secondstransmitting instead of receiving so for now let's start by just using the same delay subroutine it might not be exactly right but at least it should get us pretty close and we can adjust it
15:1515 minutes, 15 secondslater if we need to and now we need to figure out what the next bit to send is going to be so remember we put the character to send
15:2215 minutes, 22 secondsinto memory location zero two zero zero here so if we rotate right it'll rotate the
15:2915 minutes, 29 secondsrightmost bit into the carry flag and rotate all the other bits to the right as well so each time through this Loop we'll get the next bit put into the carry flag
15:3715 minutes, 37 secondsit's now depending on whether the carry flag is set or not we can send a one or a zero so we can Branch if carries set to send one otherwise we'll drop in here
15:4515 minutes, 45 secondswe'll rescind a zero then send one is here where we can send a one and then if we send a zero we need to
15:5415 minutes, 54 secondsjump down to the end because we're done transmitting this bit and like we saw before sending a zero or
16:0316 minutes, 3 secondsa one is is straightforward to send a zero we use the test and reset bit instruction to reset a bit and to send a one we use the test and set bit to set a
16:1116 minutes, 11 secondsbit and that should pretty much do it for sending a byte we've got this Loop here so down through here that sends eight
16:2016 minutes, 20 secondsbits and we just need to wrap up with the stop bit which means pulling the transmit pin high again so that it's back to its idle state
16:3016 minutes, 30 secondswe just also need to make sure that we wait before doing that because we'll have just sent the last bit so let's add a delay before the stop fit and we
16:3816 minutes, 38 secondsshould probably also add a delay here after sending the stop bit before we do anything else so I think that should do everything we need to send a character over the serial interface so let's save
16:4616 minutes, 46 secondsthis assemble it and give it a try by reprogramming the eprom with this new code
Chapter 7: Testing the circuit
16:5416 minutes, 54 secondsI'll put the eprom back in and then let's look at a scope up to that output interface here and then I'll hook the the other probe
17:0217 minutes, 2 secondsup to the rs-232 transmit pin so this should be the voltage shifted one and if I reset the computer
17:1117 minutes, 11 secondslook at that and we've got a signal that we're sending and if you look at the serial terminal program that I've got plugged in here you can see we're receiving the asterisk actually each
17:2017 minutes, 20 secondstime I reset the computer it should send another asterisk so there it goes and after it sends the asterisk if I type anything into the terminal program you can see the computer receives it just
17:2817 minutes, 28 secondslike before so now we're able to transmit and receive using a Serial interface and then you know what we're seeing on the scope is basically just what we
17:3617 minutes, 36 secondsprogram we start off high and then we go low for the start bit and then the data bits are either high or low depending on what data we're sending and then we go
17:4317 minutes, 43 secondshigh again for the Stop bit and remain idle and the output of the max 232 chip is doing exactly what we'd expect when this is high it's bringing the output to
17:5217 minutes, 52 secondsthe negative voltage level and when it goes low it brings it to the positive voltage level so here's zero and you can see it's kind of plus or minus what is this five volts per
18:0118 minutes, 1 seconddivision so it looks to be about plus or minus seven volts as advertised but there are a lot of limitations to what we're doing here you know for one
Chapter 8: Limitations and next steps
18:0818 minutes, 8 secondsthe timing is really sketchy you know we're using this bit delay which you know I guess it kind of turns out that it worked out well enough you know if you look at the scope here
18:1718 minutes, 17 secondseach of these divisions is 200 microseconds and you know this each one or zero needs to be 104 did I say
18:2518 minutes, 25 secondsmilliseconds before I meant microseconds 104 microseconds and so it's you know about right so that just kind of worked out we don't need to tweak that
18:3318 minutes, 33 secondsobviously it's working we're receiving the asterisk but we're relying on this bit delay Loop down here to to make that work
18:4118 minutes, 41 secondswhich means it's not all that simple to change speeds like if we wanted to go from 9600 to 57 6 that would get kind of tricky but an even bigger issue is that
18:5018 minutes, 50 secondsin order to transmit or receive that's all this processor can do you know during the time that we're spending here in this bit delay Loop or you know any of these other routines here where we're
18:5818 minutes, 58 secondstransmitting or receiving the processor can't do anything else useful and that includes receiving data while we're transmitting you know because we're we're transmitting here we can't
19:0619 minutes, 6 secondssimultaneously receive data you know we're transmitting this byte here then we drop down to our receiver team but rs-232 is a bi-directional interface you
19:1519 minutes, 15 secondsknow we've got two wires here for a reason it can and it can certainly operate in full duplex which means data can be both sent and received in both directions at the same time and you know
19:2419 minutes, 24 secondsas you can imagine trying to write software to handle that would be challenging so ideally we don't want to do all this low-level serial Communication in software fortunately we
19:3119 minutes, 31 secondsdon't have to it turns out they make specialized Hardware that handles timing and bit by bit transmitting and receiving and here's an example this is a universal asynchronous receiver
19:4019 minutes, 40 secondstransmitter or uart and it'll let us really simplify our serial interface and that's what I'll be doing in the next video and again if you're interested in
19:4819 minutes, 48 secondsfollowing along with that I'm now selling this kit with all the extra bits for the serial interface including the uart the max 232 a Serial uh nine pin
19:5619 minutes, 56 secondsconnector and other components and I should be shipping these in about a week or so after this video is released and of course the 6502 computer kit and
20:0520 minutes, 5 secondseverything else is all still available as well over at either.net shop so check that out if you're interested otherwise as always thanks all my patrons for
20:1320 minutes, 13 secondshelping make this video possible

Sync to video time