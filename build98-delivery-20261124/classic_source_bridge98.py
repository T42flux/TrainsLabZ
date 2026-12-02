"""Add the generic raw Classic rigid bridge package producer."""

add("ClassicSourceBridge98.cs")

edit("ClassicSourceGroundTextureInput98.cs", '''                string token = tokens[cursor++].Value;
                object value = token == "{" ? Read(depth + 1) : Unquote(token);
''', r'''                var first = tokens[cursor++];
                string token = first.Value;
                object value = token == "{" ? Read(depth + 1) : Unquote(token);
                if (depth == 0 && name is ("trackoffsets" or "trackdirections") && value is string list && token[0] != '"')
                {
                    var previous = first;
                    while (cursor < tokens.Count && (list.EndsWith(',') || tokens[cursor].Value.StartsWith(',')))
                    {
                        var next = tokens[cursor];
                        int gap = previous.Index + previous.Length;
                        if (text.AsSpan(gap, next.Index - gap).IndexOfAny('\r', '\n') >= 0) break;
                        if (next.Value is "{" or "}") break;
                        if (next.Length > 8192 - list.Length)
                            throw new InvalidDataException("Classic bridge lane declaration exceeds 8192 characters.");
                        list += next.Value;
                        previous = next;
                        cursor++;
                    }
                    value = list;
                }
''')
