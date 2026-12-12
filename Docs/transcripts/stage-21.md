Chapter 1: The problem with soft UART
0:000 secondsI've got an rs-232 serial interface built for my 6502 breadboard computer it can transmit to a Serial terminal program and if I type into the serial
0:088 secondsterminal the 6502 computer receives what I type the problem is that all of this is very CPU intensive this airport is
0:1515 secondscommunicating at 9 600 bits per second which means each bit takes 104 microseconds and the way the computer receives data is it reads each bit from Port A in a
0:2424 secondsloop here and for the timing to work we had to ensure this Loop takes exactly 104 microseconds and since the processor is running on a one megahertz clock each
0:3232 secondsclock cycle is one microsecond so all of this code to read a bit needs to take exactly 104 clock Cycles now it doesn't so we added this bit
0:4141 secondsdelay routine down here which just has a do nothing Loop that Loops 13 times and then returns
0:4949 secondsand we've also got some no op instructions here that just do nothing and all this is carefully designed to take 104 microseconds per bit but that
0:5757 secondsmeans the computer isn't doing anything else useful while it's receiving data also changing the baud rate from anything other than 9 600 bits per
1:041 minute, 4 secondssecond would be a bit of a project so this is not how most computers read serial data typically what you do is handle all the actual bit by bit data
1:121 minute, 12 secondstransfer in specialized Hardware like this universal asynchronous receiver transmitter or uart and that's what I'm going to do in this
Chapter 2: Introducing the 6551 ACIA
1:201 minute, 20 secondsvideo hook this uart up to the 6502 computer and if you'd like to follow along and experiment on your own this uart is included in my new serial interface kit
1:281 minute, 28 secondsfor the 6502 computer and in addition to that of course you can also get the 6502 computer kit and any other kits on my website as well so
1:371 minute, 37 secondscheck out eater.net shop for more information anyway if we look at the data sheet for this this is the 6551 they call it the
1:451 minute, 45 secondsasynchronous communications interface adapter or acia it's sort of the 6502 universe name for a uart but uarts may
1:531 minute, 53 secondsbe a more common or generic term for something that would Implement a Serial interface like this so I may end up using those terms interchangeably in this video
Chapter 3: Data sheet analysis
2:002 minutesbut if we look at the description it says it provides an easily implemented program controlled interface between 8-bit microprocessor based systems and
2:072 minutes, 7 secondsserial Communications equipment and it says the transmitter baud rate can be selected under program control to be either one of 15 different rates from 50
2:142 minutes, 14 secondsbaud up to 19 200 baud or you can customize it more to something else and it'll handle transmitting you know five six seven or eight bit words it'll
2:222 minutes, 22 secondshandle parity stop bits and everything else then it talks about the different registers that it has for configuring and using it but let's take a look at the hardware interface
2:302 minutes, 30 secondshere's the pin out and then they also have a basic block diagram down here of what's going on inside the chip and the block diagram shows the same pins over
2:382 minutes, 38 secondshere so we've got you know d0 through D7 or pins 18 through 25 and here's where they show that over here pins 18 through 25
2:452 minutes, 45 secondsirqb is pin 26 you can see pin 26 here and so on and actually a note about that the B at the end of irqb stands for bar
2:552 minutes, 55 secondsso you'd read this as irq bar and that refers to the more common way this is represented which is with a bar over the name
3:013 minutes, 1 secondso for example cs0 is Chip select 0 and cs1b refers to chip Select 1 bar
3:093 minutes, 9 secondsso you can see those are pins two and three and so this chip has two chip select signals and in order to communicate with the rest of the computer at all both of those signals
3:183 minutes, 18 secondshave to be active but chip select 0 is just a normal active High signal whereas chip select one is an active low signified by the bar over it or the B I
3:273 minutes, 27 secondsguess so for the rest of the computer to be able to talk to this chip at all chip select 0 has to be high and Chip select one has to be low
3:353 minutes, 35 secondsand I'll just point out that this data sheet doesn't actually explain this convention anywhere this is just something you're expected to figure out I guess um you know there's all sorts of
3:443 minutes, 44 secondsconventions out there you could have the the bar over the name like this you could have a little bubble here like this you might have a little triangle thing
3:533 minutes, 53 secondshere however that goes something like that you know or sometimes you'll see a slash in front of the name like this which is
4:004 minuteseasier to typeset but I guess it's supposed to make it look like it was supposed to have a bar over the top but then the bar kind of fell off but anyway so when you're reading a data sheet it might not be obvious what notation
4:094 minutes, 9 secondsthey're using but one clue is to look at the pin descriptions for example if we look at the pin descriptions for the chip select
4:164 minutes, 16 secondsit says the chip is selected when chip select 0 is high and Chip select one is low so that's a clue but anyway
4:244 minutes, 24 secondsyou can see that the rest of the pins on this side over here are for interfacing with the rest of the 6502 computer and the pins on this side for the most part
4:314 minutes, 31 secondsmake up the rs-232 serial interface and right now I'm not planning to use most of these the basic serial interface really only
4:384 minutes, 38 secondsrequires transmit data and receive data and of course ground so I'll just start with those two you can see transmit data here and receive data here and this diagram kind
4:474 minutes, 47 secondsof shows how it works so it receives those data bits they get read and shifted into an internal receiver data register at the correct baud rate which
4:554 minutes, 55 secondswe can configure then when that whole byte will be sitting in that data register waiting to be read all eight bits At Once by the computer on d0
5:025 minutes, 2 secondsthrough D7 as a single operation then the computer can go back to doing other stuff as more data is received and for transmitting again the computer can put an entire byte into the transmitter data
5:115 minutes, 11 secondsregister as a single operation then get back to doing other stuff while this chip handles transmitting at one bit at a time using the correct timing and such
5:205 minutes, 20 secondsand the interesting part is you know how does this interface with the data bus and the CPU and everything but let's just start hooking it up and I'll get to
5:265 minutes, 26 secondsthat so I'll add the 6551 uart here power is pin 15. and ground is pin one
Chapter 4: Wiring the UART to RS-232
5:355 minutes, 35 secondsand I suppose I should power off the computer while I'm doing this so let's start with this side here the rs-232 stuff since we're actually not using most of it
5:435 minutes, 43 secondsbut we are using transmit data and receive data but we can't just hook that a transmit receive data coming in from our serial Port directly into the uart as I talked about in previous videos
5:515 minutes, 51 secondsrs-232 uses a positive and negative 10 volt or so signaling not the zero and five volt logic signal so we still have
5:595 minutes, 59 secondsto use the max 232 chip as a charge pump to convert the voltage levels but you know instead of manipulating those signals directly via The Versatile
6:086 minutes, 8 secondsinterface adapter here we'll hook the receive data out from the max 232 to the receive data pin on the uart
6:166 minutes, 16 secondsand the transmit data pin on the uart goes to the transmit data in on the max 232.
6:236 minutes, 23 secondsso let's transmit data and receive data we're not using ready to send or clear descend we're not using data terminal ready or data set ready we're not using
6:306 minutes, 30 secondsdata carrier detect or receive clock for the baud rate generator but we do need to provide a crystal oscillator here on pin 6 and 7 for the baud rate clock
6:396 minutes, 39 secondsgenerator if we look at the description of those pins it says they're normally directly connected to the external Crystal to derive the various baud rates
6:476 minutes, 47 secondsyou can also provide your own clock if you need some other weird baud rate but if we just want to use the standard rate we need to come up with a
6:546 minutes, 54 seconds1.8432 megahertz Crystal so I've got one of those here it's included in the serial interface kit if
7:017 minutes, 1 secondyou happen to get one of those from me and then to hook it up back here somewhere they've got a schematic of how you're supposed to hook up the crystal
7:097 minutes, 9 secondsso it shows the crystal here across pin 6 and 7. and then in parallel with that is a one Mega Ohm resistor
7:177 minutes, 17 secondsand then on pin six here there's a 30 picofarad capacitor going to ground so let's put that one Mega Ohm resistor
7:237 minutes, 23 secondsacross pin six and seven then I'll wedge the crystal in here across pin six and seven and finally from pin six to ground with that 30
7:327 minutes, 32 secondspicofarad capacitor so that pretty much takes care of all the pins on this side that we're planning to use
Chapter 5: Data bus integration
7:397 minutes, 39 secondsso now the interesting part is how this communicates with the rest of the computer so the eight data lines here connect to the data bus of the computer and that's
7:487 minutes, 48 secondsthe same data bus that connects the CPU to the the ROM to the ram to The Versatile interface adapter and everything that we've been using for i o
7:567 minutes, 56 secondsso far so now we're adding this uart onto the data bus as well and this is going to present some challenges because we need
8:038 minutes, 3 secondsto make sure that when the CPU is using the data bus to talk to the uart it's not going to interfere with the ROM or Ram or anything else
8:118 minutes, 11 secondsand of course when it's talking to the ROM Ram or other i o we need to make sure it doesn't interfere with this new uart we're adding because the nature of the data
8:198 minutes, 19 secondsbus is that all these things are connected simultaneously and you need some way of ensuring that at any given moment only one thing is transmitting and only the one thing is receiving on
8:278 minutes, 27 secondsthat data bus so to simplify that in this design the CPU is always involved so it's always the CPU transmitting to or receiving
8:368 minutes, 36 secondsfrom one of these other devices so that means if you have data in memory let's say and you want to send it out the serial Port even though the memory and
8:448 minutes, 44 secondsuart are connected together through this data bus now now we've added this data bus to the uart it'll have to go through the CPU
8:518 minutes, 51 secondsthe CPU would read a byte from memory into an internal register across the data bus and then it would write that byte back out on the bus to the uart to
9:009 minutesget sent then the CPU would read from memory again to get the next byte then write that next byte out on the data bus to the uart and so on
9:089 minutes, 8 secondsis it perhaps you've heard of something called programmed IO or Pio that's what this is there needs to be a program running on the CPU moving each byte of
9:169 minutes, 16 secondsdata from the i o to the memory or vice versa so a more efficient method which would be much more complex is direct memory
9:249 minutes, 24 secondsaccess where the i o device like the uart here could directly pull data from memory or put data into memory as it
9:319 minutes, 31 secondssends and receives without involving the CPU with for each byte so if you've heard of dma or direct memory access that's what that is
9:399 minutes, 39 secondsbut for that to work you've got to have some mechanism for bus arbitration you know deciding and switching which of these different devices that's connected
9:469 minutes, 46 secondsto the bus is the is the bus master so bus Master refers to whichever device gets to control the bus at any point in time and bus arbitration is some sort of
9:559 minutes, 55 secondsprocess for switching bus Masters but in the 6502 architecture unless you do some weird stuff the CPU is just always going
10:0210 minutes, 2 secondsto be the bus master so if you want to see me do some weird stuff I did Implement some kind of sketchy dma when I attached a VGA interface to this so you can you know check that out over
10:1110 minutes, 11 secondsthere but anyway in this case the CPU is going to control when the uart will access the data bus and the way it's going to do that is using these control
10:1810 minutes, 18 secondssignals now I mentioned chip select lines before and the way they work is that unless chip select 0 is high and Chip select
10:2610 minutes, 26 secondsone bar is low the data lines here will effectively be disconnected from the bus they'll be in a high impedance state
10:3410 minutes, 34 secondsand so that's how the CPU can disconnect this entire chip from from the rest of the bus so what we need is some logic connected to those two pins the chip select pins
Chapter 6: Address decoding logic
10:4310 minutes, 43 secondsthat let the CPU indicate when it wants to talk to the uart and the way the CPU generally indicates what it's talking to is using the these
10:5110 minutes, 51 secondsaddress lines these green wires you know because in addition to the eight data bits uh that connect everything there
10:5810 minutes, 58 secondsare 16 address bits that the CPU uses to pinpoint a particular address for the data that's on the data bus so if it wants to talk to a particular device
11:0611 minutes, 6 secondsthere's some address that that device will recognize on the address bus so the CPU will put that address on the address bus and then put the data on the
11:1511 minutes, 15 secondsdata bus or put that address on the address bus and then read data from the data bus expecting it to come from whatever device it's addressing so let's look at how that works here's the
11:2311 minutes, 23 secondsaddress map of the computer and it shows address bits a0 through a15 and if a15 is high then that says the CPU is
11:3111 minutes, 31 secondstalking to the ROM and then the rest of the address bits indicate where in ROM it's reading from and you can see that on the schematic
11:3711 minutes, 37 secondsso here's the CPU in a0 through a15 are connected to this bus here and then a0 through A14 are connected to the address
11:4511 minutes, 45 secondslines on the ROM but a15 is down here and then it gets inverted so if a15 is high it gets inverted it's low and then
11:5211 minutes, 52 secondsit goes into the active low chip select for the ROM which enables the ROM only when address 15 is high and that has the effect that whenever the CPU is talking
12:0012 minutesto an address where a15 is high so that could be one you know all zeros or you know eight zero zero zero hex through
12:0812 minutes, 8 secondsone you know all ones which is ffffx any addresses in that range are rom addresses and if the CPU is talking to some other
12:1612 minutes, 16 secondsaddress where a15 is zero then the ROM chip won't be active similarly for the ram in that case a15 and A14 both have to be
12:2412 minutes, 24 secondslow and then the rest of the address bits are used to you know for the specific Ram address and so if we take a look at the schematic it's a little bit more complicated for the ram chip
12:3212 minutes, 32 secondsbecause of some you know timing stuff you can check out one of my previous videos for details on that but here's the ram chip and if address 15 is low it
12:4012 minutes, 40 secondsgets inverted then inverted again and goes into the active low chip select for the ram then address 14 actually goes
12:4812 minutes, 48 secondsinto the active low output enable so both address 14 and 15 have to be low in order to read from the RAM and then the rest of the bits are used to figure out
12:5612 minutes, 56 secondswhere in Ram so that makes the ram addresses zero zero zero through three FFF and then everything from four zero zero
13:0413 minutes, 4 secondszero through eight zero zero zero is kind of available for Io and right now The Versatile interface adapter is active on the bus anytime a
13:1213 minutes, 12 seconds15 a 14 and a 13 are zero one one and then the interface adapter has four address lines connected to it because it's got 16 registers in it to handle
13:2013 minutes, 20 secondsthe various things it does and those four address lines let you select whichever you want of those 16 registers so if we look at how that works you see
13:2713 minutes, 27 secondsaddress 15 is inverted and then it gets ended with address 14 that gets inverted and then that goes into the active low
13:3513 minutes, 35 secondschip select 2. so that'll be active low when address 15 is 0 and address 14 is 1. then chip select one is just
13:4213 minutes, 42 secondsconnected directly to address 13. so the chip will be enabled whenever these address bits are 0 1 1.
13:5013 minutes, 50 secondsand then address 0 through address 3 are connected to the register select pins and that's it
13:5813 minutes, 58 secondsso these other bits here you know address 4 through address 12 are Never Getting looked at so if you assume they're all zero then the address range
14:0514 minutes, 5 secondsis six zero zero zero through six zero zero f for those 16 registers in the Via yeah but these other bits could be anything you know if we had zero one one
14:1314 minutes, 13 secondsand then the rest zeros that would be a seven you know followed by whatever so seven zero zero zero through seven zero zero f would actually also you know
14:2114 minutes, 21 secondsenable the Via and access its 16 registers so there's actually lots of different addresses you can use to talk to the Via but I've just been using six
14:2814 minutes, 28 secondszero zero zero through six zero zero f or at least that range so where does our new uart fit into this well it's actually pretty simple to add
14:3614 minutes, 36 secondsit at address 5000 because it's pretty simple to check if address 15 is zero address 14 is 1 and then if address 12
14:4314 minutes, 43 secondsis one so here's a new schematic where I added the 6551 uart and it's connected to the max 232 here's the transmit receive
14:5214 minutes, 52 secondslines there and the max 232 has all its capacitors for the charge pump and is connected to the de90 connector but on the uart I've got all the data lines
15:0015 minuteshere hooked up to the data bus just like we did and here's the crystal oscillator resistor and capacitor but let's take a
15:0715 minutes, 7 secondslook at the chip select lines so Chip select one is active low indicated by the bar over the top there and that's connected on down to this logic here
15:1515 minutes, 15 secondsthat's going to go low when address 15 is high or no excuse me when address 15 is low because it gets inverted and then when address 14 is high then
15:2315 minutes, 23 secondsthis goes low and it goes into chip select one which is active low so that's going to be active but chip select 0 also needs to
15:3115 minutes, 31 secondsbe active and it's active high so it's connected right here just to address 12.
15:3415 minutes, 34 secondsso address 12 has to be high address 14 has to be high and then address 15 has to be low then address 0 and 1 select which of the
15:4215 minutes, 42 secondsfour registers we're talking to in the uart and so address 0 and 1 are connected to register select 0 and register select one and so that means the CPU can get to the
15:5015 minutes, 50 secondsfour registers in the uart by talking to addresses five zero zero zero through five zero zero three or you know like I said if these bits in here had different
15:5815 minutes, 58 secondsvalues then you could have other addresses that would also work but you want to use caution because if address 13 happened to be a one then that would
Chapter 7: Connecting control signals
16:0616 minutes, 6 secondsalso activate the Via right zero one one so this actually has to be a zero and then same here if address 12 were a one then that would activate the uart so
16:1516 minutes, 15 secondsthis has to be a zero and that also happens to mean that any address that starts with 0 1 1 1 is going to be
16:2216 minutes, 22 secondstrouble because that would enable both of these chips at the same time so any address of seven zero zero zero through
16:2916 minutes, 29 secondsseven FFF you don't ever want to touch you know we can't ever use these addresses for anything with this particular architecture so you know is
16:3716 minutes, 37 secondsthat wasteful well like many things in engineering it's a trade-off you know if we needed more addresses for or for more memory or
16:4416 minutes, 44 secondsi o or something then you know maybe we should be careful not to waste any but if we don't need those addresses then the Simplicity of the logic circuitry uh
16:5316 minutes, 53 secondsthat you know we're able to do with this design is is a good thing you know our entire address decoding is you know three nand gates so that's the upside of
17:0117 minutes, 1 secondthis particular design choice is we can avoid much more complex address decoding logic this way so let's hook this up
17:0817 minutes, 8 secondschip select one is pin three and that comes from this signal up here which is the output of that nand gate that goes low when a15 is low and A14 is high and
17:1617 minutes, 16 secondsthen chip select 0 is pin two and that goes around to address 12 so that the uart won't be active unless address 12
17:2317 minutes, 23 secondsis high as well and then address 12 here is going to be pin 22 on the CPU so let me get that hooked up here to the right
17:3217 minutes, 32 secondspin there we go so this ensure that now when we're reading a writing from 5000 we'll be talking to this chip or this chip
17:3917 minutes, 39 secondswill be active but there are four different registers in that chip so writing to five zero zero zero we'll put data in the transmitter data register reading from 500 will read data from the
17:4817 minutes, 48 secondsreceiver data register but there's another three registers the status register control register and command register that we can read and write from and so those addresses will be five zero
17:5617 minutes, 56 secondszero one five zero zero two and five zero zero three so to tell it which of the four addresses we're using we'll hook up these two register select lines
18:0318 minutes, 3 secondsso register select 0 is pin 13 and that goes to address line zero and register select one is pin 14 and that goes to
18:1118 minutes, 11 secondsaddress line one and it's getting a little bit tight in here so we've got to register selects our chip selects and then we've got our read write signal and
18:2018 minutes, 20 secondsthis is how the CPU says whether it's reading data from the data bus or writing data to the data bus you know rwb might be better written as read
18:2918 minutes, 29 secondsslash right bar so it's either if it's active High then it's reading if it's active low it's writing and this is from the
18:3718 minutes, 37 secondsperspective of the CPU so if it's reading it's pulling data out of one of these registers and putting it onto the data bus if the CPU is writing then the
18:4518 minutes, 45 secondsCPU is putting data on the data bus and trying to write it into one of these registers well not the receiver data register but one of these other ones you
18:5318 minutes, 53 secondsknow which one well that's what the register select pins do and so the CPU has a corresponding read write pin here which is pin 34 and that just goes
19:0119 minutes, 1 seconddirectly to the read write pin down here on pin 28 of the uart and then finally there's the timing and control so V2
19:0919 minutes, 9 secondshere refers to the system clock which is this one megahertz oscillator right here so we can just connect the output of that into pin 27 and the 6551 chip is
19:1919 minutes, 19 secondsspecifically designed to work with the 6502 processor so we don't really have to do anything complicated to get the bus timing to work we just feed it the same clock and the timing requirements
19:2719 minutes, 27 secondsare designed so it just works and then lastly we've got the reset pin that's a pin four and I'll connect it to our reset button here so when we reset the
19:3519 minutes, 35 secondsrest of the computer the 6551 is reset as well and so that's all these pins here except for the interrupt request pin that would go to the irq line here
19:4319 minutes, 43 secondson the CPU but that's currently connected to the versatile interface adapter and you know without a little extra logic we can only have one of them directly connected so I'll leave that
19:5219 minutes, 52 secondsalone for now perhaps we can hook it up later and so that's pretty much everything we need to get the 6551 connected into our 6502 computer
19:5919 minutes, 59 secondsexcept that in looking over this and checking that everything was hooked up right I realized that the data lines are completely backwards
Chapter 8: Data line correction
20:0820 minutes, 8 secondsso that definitely would have caused some problems so let's try doing that again so d0 is here
20:1620 minutes, 16 secondsand then that's going to connect to d0 up here and I think I had connected it over to D7 instead of d0 before
20:2320 minutes, 23 secondsthen we'll hook D1 to D1 D2 to D2 and and so on and I'll try to make this somewhat tidy
20:3120 minutes, 31 secondsand get the rest of these hooked up the right way and there we go I'll tidy this up a little bit more and I think with that now we've got everything connected
20:3920 minutes, 39 secondsproperly yeah and this one certainly would have been a fun one to troubleshoot if I hadn't caught it earlier because everything would have worked properly except the data and commands and everything that were being
20:4720 minutes, 47 secondssent to the 6551 all the bits would be flipped around so it just wouldn't wouldn't behave properly so I'm glad I caught that because I could have led to
20:5520 minutes, 55 secondsa lot of head scratching so with the hardware all hooked up we've now got access to the four registers the data register is at address five zero zero
21:0321 minutes, 3 secondszero and depending on whether we're reading or writing we're either reading from the receiver data register or writing to the transmitter data register
21:0921 minutes, 9 secondsand the data sheet explains that here where it talks about the register select pins so if both register selects are low
21:1721 minutes, 17 secondsthen it shows that we can write and read the transmit and receiver data registers if the register selects are 0 and 1 that
21:2421 minutes, 24 secondslets us read the status register so I can Define the status register at address 5001 then if the register
21:3121 minutes, 31 secondsselects are 1 0 that lets us read and write the command register so the command register is going to be at address 5002
21:4121 minutes, 41 secondsonly if the register selects are 1 1 that lets us read and write the control register so the control register is going to be at address 5003
21:5021 minutes, 50 secondsand at this point it's just a matter of loading a value into the a register and then storing it to one of these addresses or in order to read one of the registers
21:5821 minutes, 58 secondsyou can just load from one of the addresses into the a register but I think at this point I'm going to save all that for the next video since there's actually a whole bunch of different options to explore here but if
22:0722 minutes, 7 secondsyou're following along with these videos in real time I'd encourage you to hook all this up and then take a look at the data sheet where it describes the different registers and give it a try
22:1522 minutes, 15 secondsyourself and you know if you get stuck I'll be back in a few weeks with a new video where I'll hopefully have something working but in the meantime I definitely
22:2222 minutes, 22 secondsrecommend giving it a try and as always you can get schematics data sheets and kits and everything on my website eater.net 6502 and of course thanks to
22:3022 minutes, 30 secondsall my patrons who are a big help in making these videos possible so thanks again

Sync to video time