"""Strict KUID-indexed CDP reader. No TZARC access; original inputs read-only."""
from pathlib import Path,PurePosixPath
import struct,re,sys
H=Path(__file__).resolve().parent;R=H.parents[1];sys.path.insert(0,str(R/'tools/research/scripts'));sys.path.insert(0,str(H/'vendor'))
from chump_read import parse_chump

def chunks(data):
    rows=[];pos=0
    while pos<len(data):
        if pos+6>len(data):raise ValueError('Truncated chump tag')
        length=struct.unpack_from('<I',data,pos)[0];end=pos+4+length;n=data[pos+4]
        if n<1 or end>len(data)or pos+6+n>end:raise ValueError('Invalid chump tag bounds')
        name=data[pos+5:pos+5+n]
        if name[-1]!=0:raise ValueError('Unterminated chump tag name')
        name=name[:-1].decode('utf-8');kind=data[pos+5+n];raw=data[pos+6+n:end];rows.append((name,kind,raw,data[pos:end]));pos=end
    return rows

def key(text):
    m=re.fullmatch(r'<?kuid2?:(-?\d+):(\d+)(?::(\d+))?>?',text,re.I)
    if not m:raise ValueError('Invalid KUID '+text)
    return int(m[1]),int(m[2]),int(m[3]or 0)

def cdp_assets(path):
    p=Path(path)
    if '.tzarc'in p.name.lower():raise PermissionError('Excluded TZARC filename')
    data=p.read_bytes()
    if len(data)<16 or data[:4]!=b'ACS$'or struct.unpack_from('<I',data,12)[0]!=len(data)-16:raise ValueError('Invalid CDP header/body size '+str(p))
    top=chunks(data[16:]);assetNode=next(row for row in top if row[0]=='assets'and row[1]==0);results=[]
    for name,kind,raw,_ in chunks(assetNode[2]):
        if kind!=0:raise ValueError('Non-container CDP asset')
        identity=key(name);nodes=chunks(raw);cfgbody=b''.join(row[3]for row in nodes if row[0]not in ['files','compression','dsid']);config=b'ACS$'+struct.pack('<III',1,0,len(cfgbody))+cfgbody;cfg=parse_chump(config)
        encoded=cfg.get('kuid')
        if isinstance(encoded,dict):
            u,c=map(int,encoded['kuid'].split(':'));v=int(encoded.get('version',0));assert(u,c)==identity[:2]and(v==identity[2]or(u<0 and v==127 and identity[2]==0)),(identity,encoded)
        else:assert isinstance(encoded,list)and encoded[0]==identity[1],(identity,encoded)
        results.append(dict(key=identity,name=name,config=cfg,configBytes=config,nodes=nodes))
    return results

def files_in(nodes,prefix=''):
    for name,kind,data,_ in nodes:
        path=prefix+name;p=PurePosixPath(path.replace('\\','/'))
        if p.is_absolute()or'..'in p.parts or ':'in path or '.tzarc'in p.name.lower():raise ValueError('Unsafe/excluded CDP file '+path)
        if kind==0:yield from files_in(chunks(data),str(p)+'/')
        elif kind==4:yield str(p),data
        else:raise ValueError('Unexpected CDP file node '+path)

def extract_asset(asset,destination):
    from cdpunpack.lzss import decompress_lzss
    from cdpunpack.bitreader import BitReader
    import cdpunpack.lzss as lzss,cdpunpack.huffman as huffman
    from cdp_compression import decode_bitstream
    class StrictBits(BitReader):
        def read_bit(self):
            if self.position>=self.num_bits:raise ValueError('Truncated CDP compressed bitstream')
            return super().read_bit()
        def read_bits(self,n):
            if self.position+n>self.num_bits:raise ValueError('Truncated CDP compressed bitstream')
            return super().read_bits(n)
    lzss.BitReader=huffman.BitReader=StrictBits
    lzss.decompress_bitstream=decode_bitstream
    destination=Path(destination);destination.mkdir(parents=True,exist_ok=False);(destination/'config.chump').write_bytes(asset['configBytes']);(destination/'config.json').write_text(__import__('json').dumps(asset['config'],indent=2)+'\n',encoding='utf-8');rows=[]
    compression=next((row[2].rstrip(b'\0').decode()for row in asset['nodes']if row[0]=='compression'),None)
    if compression not in ['LZSS',None]:raise ValueError('Unreviewed CDP compression '+compression)
    fileNode=next((row for row in asset['nodes']if row[0]=='files'),None)
    if fileNode:
        for name,blob in files_in(chunks(fileNode[2])):
            if len(blob)<4:raise ValueError('Missing CDP file-size prefix')
            expected=struct.unpack_from('<I',blob)[0]
            if expected>256*1024*1024:raise ValueError('CDP file-size budget exceeded')
            raw=decompress_lzss(blob[4:],expected)if compression else blob
            if len(raw)!=expected:raise ValueError('CDP output-size mismatch')
            p=destination/name;p.parent.mkdir(parents=True,exist_ok=True);p.write_bytes(raw);rows.append(dict(path=name,bytes=len(raw),sha256=__import__('hashlib').sha256(raw).hexdigest()))
    return rows
