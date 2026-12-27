"""Physical CR/LF source lines. Legacy byte values are never Unicode line breaks."""


def source_lines(text,keepends=False):
    parts=text.replace('\r\n','\n').replace('\r','\n').split('\n')
    if keepends:return [part+'\n' for part in parts[:-1]]+([parts[-1]] if parts[-1] else [])
    return parts[:-1] if not parts[-1] else parts
