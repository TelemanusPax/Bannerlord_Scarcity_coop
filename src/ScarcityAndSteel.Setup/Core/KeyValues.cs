using System;
using System.Collections.Generic;
using System.Text;

namespace ScarcityAndSteel.Setup.Core
{
    /// <summary>One key of a Valve KeyValues (.vdf, .acf) file: either a value or a block of children.</summary>
    public sealed class KvNode
    {
        public KvNode(string key, string value, List<KvNode> children)
        {
            Key = key;
            Value = value;
            Children = children;
        }

        public string Key { get; }

        /// <summary>The value, or null for a block.</summary>
        public string Value { get; }

        /// <summary>The children of a block, or null for a value.</summary>
        public List<KvNode> Children { get; }

        /// <summary>The first child with this key (keys compare without case), or null.</summary>
        public KvNode Child(string key)
        {
            if (Children == null) return null;
            foreach (var child in Children)
            {
                if (string.Equals(child.Key, key, StringComparison.OrdinalIgnoreCase)) return child;
            }
            return null;
        }

        /// <summary>The value of the first child with this key, or null.</summary>
        public string this[string key] => Child(key)?.Value;
    }

    /// <summary>
    /// Reads the text KeyValues format Steam uses for libraryfolders.vdf and appmanifest_*.acf: quoted or bare
    /// tokens, { } blocks, // comments and backslash escapes. Conditions such as [$WIN32] are skipped.
    /// </summary>
    public static class KeyValues
    {
        /// <summary>Parses the text into a root block whose children are the file's top-level keys.</summary>
        public static KvNode Parse(string text)
        {
            var tokens = Tokenize(text ?? string.Empty);
            int position = 0;
            return new KvNode(string.Empty, null, ParseBlock(tokens, ref position));
        }

        private static List<KvNode> ParseBlock(List<Token> tokens, ref int position)
        {
            var children = new List<KvNode>();
            while (position < tokens.Count)
            {
                var token = tokens[position++];
                if (token.Kind == TokenKind.Close) return children;
                if (token.Kind == TokenKind.Open) continue; // a block without a key: tolerate it
                if (position >= tokens.Count) break;

                var next = tokens[position++];
                if (next.Kind == TokenKind.Open)
                {
                    children.Add(new KvNode(token.Text, null, ParseBlock(tokens, ref position)));
                }
                else if (next.Kind == TokenKind.Text)
                {
                    children.Add(new KvNode(token.Text, next.Text, null));
                }
                else
                {
                    return children; // a key straight before "}": drop it
                }
            }
            return children;
        }

        private enum TokenKind { Text, Open, Close }

        private struct Token
        {
            public TokenKind Kind;
            public string Text;
        }

        private static List<Token> Tokenize(string text)
        {
            var tokens = new List<Token>();
            int i = 0;
            while (i < text.Length)
            {
                char c = text[i];
                if (char.IsWhiteSpace(c) || c == '﻿')
                {
                    i++;
                }
                else if (c == '/' && i + 1 < text.Length && text[i + 1] == '/')
                {
                    while (i < text.Length && text[i] != '\n') i++;
                }
                else if (c == '{')
                {
                    tokens.Add(new Token { Kind = TokenKind.Open });
                    i++;
                }
                else if (c == '}')
                {
                    tokens.Add(new Token { Kind = TokenKind.Close });
                    i++;
                }
                else if (c == '[')
                {
                    while (i < text.Length && text[i] != ']') i++;
                    i++;
                }
                else if (c == '"')
                {
                    i++;
                    var sb = new StringBuilder();
                    while (i < text.Length && text[i] != '"')
                    {
                        if (text[i] == '\\' && i + 1 < text.Length)
                        {
                            char e = text[i + 1];
                            sb.Append(e == 'n' ? '\n' : e == 't' ? '\t' : e);
                            i += 2;
                        }
                        else
                        {
                            sb.Append(text[i++]);
                        }
                    }
                    i++; // closing quote
                    tokens.Add(new Token { Kind = TokenKind.Text, Text = sb.ToString() });
                }
                else
                {
                    int start = i;
                    while (i < text.Length && !char.IsWhiteSpace(text[i]) && text[i] != '{' && text[i] != '}' &&
                           text[i] != '"')
                    {
                        i++;
                    }
                    tokens.Add(new Token { Kind = TokenKind.Text, Text = text.Substring(start, i - start) });
                }
            }
            return tokens;
        }
    }
}
