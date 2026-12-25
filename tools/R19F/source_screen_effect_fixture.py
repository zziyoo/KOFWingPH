"""Original visual inputs. Independent of any private actor ID/state/assets."""

def constrain(text,case):
    if case not in ('projected','wide','small','one','finite','root-and-helper','no-top',
                    'actor-space','dynamic-scale','zero-scale','negative-scale','fraction-unproved',
                    'layer-aux','position-unproved','wrong-facing','nonstatic-bind','dynamic-render-order','helper-pause'):
        raise ValueError(case)
    target='left';top='1';scale=(('500.0','10.0') if case=='wide' else
                                ('0.5','2.5') if case=='small' else ('1','1') if case=='one' else ('7.5','2.0'))
    pos='';facing='';bind='-1';extra=''
    if case=='no-top':top='0'
    if case=='actor-space':target='p1'
    if case=='zero-scale':scale=('0','2')
    if case=='negative-scale':scale=('-1','2')
    if case=='fraction-unproved':scale=('1.1234567','2')
    if case=='dynamic-scale':scale=('Var(20)','2')
    if case=='wrong-facing':facing='facing=-1\n'
    if case=='nonstatic-bind':bind='3'
    if case=='position-unproved':pos='pos=16,5\n'
    if case=='layer-aux':extra='sprpriority=7\n'
    if case=='dynamic-render-order':top='Var(20)'
    marker='[State local, original effect]\ntype=Explod\n'
    rows=text.split(marker)
    if len(rows)!=4:raise ValueError('original effect corpus unexpectedly differs')
    out=rows[0]
    for index,body in enumerate(rows[1:]):
        if index!=2 or case in ('root-and-helper','helper-pause'):
            if case=='finite' and index==0: out+=marker+body;continue
            key='postype=p1\nownpal=1\n'
            if key not in body:raise ValueError('original placement missing')
            ignore=0 if index==2 and case=='root-and-helper' else 1
            replacement=f'postype={target}\n{pos}ontop={top}\nscale={scale[0]},{scale[1]}\nbindtime={bind}\nignorehitpause={ignore}\n{facing}{extra}ownpal=1\n'
            body=body.replace(key,replacement,1)
        out+=marker+body
    return out
