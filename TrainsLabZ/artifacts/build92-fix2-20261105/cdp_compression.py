"""Strict CDP bitstream adapter. Preserve uint32 flag-word rollover in Python.
Wire layout cross-checked against MIT emmaworley/cdptool lzss.rs; license retained
with the pinned reader under vendor/LICENSE. No missing bytes are synthesized.
"""
def decode_bitstream(stream,size,distance_bits,extra_bits):
    pos=0;out=bytearray();mask=(1<<distance_bits)-1;overflow=(1<<(16-distance_bits))-1
    def read(n):
        nonlocal pos
        count=n//8
        if pos+count>len(stream):raise ValueError('Truncated CDP bitstream payload')
        value=int.from_bytes(stream[pos:pos+count],'little');pos+=count;return value
    def match(distance,length):
        distance=max(1,distance)
        for _ in range(min(length,size-len(out))):out.append(out[-distance]if distance<=len(out)else 0)
    flags=0;bit=32
    def flag():
        nonlocal flags,bit
        if bit==32:flags=read(32);bit=0
        value=(flags>>bit)&1;bit+=1;return value
    while len(out)<size:
        first=flag()
        if distance_bits==8:
            if not first:out.append(read(8));continue
            # A length code may straddle the flag-word boundary. Its remaining
            # bits precede this token's payload; do not drop the partial token.
            length=flag()|(flag()<<1)|(flag()<<2)
            if length==7:length=read(8)
            match(read(8),length+3)
        elif not first:
            if not flag():out.append(read(8))
            else:
                count=min(read(8)+3,size-len(out))
                for _ in range(count):out.append(read(8))
        else:
            word=read(16);length=word>>distance_bits
            if length==overflow:length=read(8)
            match(word&mask,length+3)
    return bytes(out)
