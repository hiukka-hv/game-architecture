using System;
using System.IO;
using System.Security.Cryptography;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityArchitect.Systems.PlayerProgress;

namespace UnityArchitect.Platforms.Unity.PlayerProgress
{
    internal sealed partial class UnityCloudSaveEnvelopeCodec
    {
        // Json.NET accepts non-JSON extensions. Bound and check the strict v1 grammar before creating its DOM.
        // V1 has only Int32 numerical fields; fractions/exponents are not valid field representations.
        private sealed class SyntaxGuard
        {
            private readonly string _text;
            private int _position;
            private int _tokens;

            internal SyntaxGuard(string text)
            {
                _text = text;
            }

            internal void Validate()
            {
                Value(0);
                WhiteSpace();
                Require(_position == _text.Length);
            }

            private void Value(int depth)
            {
                RequireLimit(depth <= MaximumJsonDepth && ++_tokens <= MaximumJsonTokens);
                WhiteSpace();
                Require(_position < _text.Length);
                char first = _text[_position];
                if (first == '{' || first == '[')
                {
                    bool isObject = first == '{';
                    _position++;
                    WhiteSpace();
                    char end = isObject ? '}' : ']';
                    if (Take(end))
                    {
                        return;
                    }
                    do
                    {
                        if (isObject)
                        {
                            RequireLimit(++_tokens <= MaximumJsonTokens);
                            String();
                            WhiteSpace();
                            Require(Take(':'));
                        }
                        Value(depth + 1);
                        WhiteSpace();
                        if (Take(end))
                        {
                            return;
                        }
                        Require(Take(','));
                        WhiteSpace();
                    } while (true);
                }
                if (first == '"')
                {
                    String();
                    return;
                }
                if (first == 't' || first == 'f' || first == 'n')
                {
                    string literal = first == 't' ? "true" : first == 'f' ? "false" : "null";
                    foreach (char character in literal)
                    {
                        Require(Take(character));
                    }
                    return;
                }
                Take('-');
                int start = _position;
                Require(_position < _text.Length && _text[_position] >= '0' && _text[_position] <= '9');
                bool isZero = Take('0');
                if (!isZero)
                {
                    while (_position < _text.Length && _text[_position] >= '0' && _text[_position] <= '9')
                    {
                        _position++;
                    }
                }
                Require(_position - start <= 10);
            }

            private void String()
            {
                Require(Take('"'));
                bool hasHighSurrogate = false;
                while (_position < _text.Length)
                {
                    char character = _text[_position++];
                    if (character == '"')
                    {
                        Require(!hasHighSurrogate);
                        return;
                    }
                    Require(character >= 32);
                    if (character == '\\')
                    {
                        Require(_position < _text.Length);
                        character = _text[_position++];
                        if (character == 'u')
                        {
                            int code = 0;
                            for (int index = 0; index < 4; index++)
                            {
                                Require(_position < _text.Length && Uri.IsHexDigit(_text[_position]));
                                char digit = _text[_position++];
                                code = code * 16 + (digit <= '9' ? digit - '0' :
                                    char.ToLowerInvariant(digit) - 'a' + 10);
                            }
                            character = (char)code;
                        }
                        else
                        {
                            Require("\"\\/bfnrt".IndexOf(character) >= 0);
                        }
                    }
                    if (hasHighSurrogate)
                    {
                        Require(char.IsLowSurrogate(character));
                        hasHighSurrogate = false;
                    }
                    else
                    {
                        Require(!char.IsLowSurrogate(character));
                        hasHighSurrogate = char.IsHighSurrogate(character);
                    }
                }
                Require(false);
            }

            private bool Take(char expected)
            {
                if (_position >= _text.Length || _text[_position] != expected)
                {
                    return false;
                }
                _position++;
                return true;
            }

            private void WhiteSpace()
            {
                while (_position < _text.Length && " \t\r\n".IndexOf(_text[_position]) >= 0)
                {
                    _position++;
                }
            }
        }
    }
}
