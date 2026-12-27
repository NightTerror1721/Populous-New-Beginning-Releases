using System;
using Populous.Conversion.Pack;
using Populous.Data.Content;
using Populous.Formats.Binary;
using Populous.Formats.Video;

namespace Populous.Conversion.Video
{
    /// <summary>A video of the player's pack, decoded as it plays. One thread at a time may ask for pictures.</summary>
    public sealed class OriginalMovie
    {
        private readonly TgqMovie _movie;
        private readonly TgqFrameDecoder _decoder;
        private readonly string _name;

        internal OriginalMovie(TgqMovie movie, string name)
        {
            _movie = movie;
            _name = name;
            _decoder = new TgqFrameDecoder(movie.Width, movie.Height);
        }

        /// <summary>Pixels across; the picture is shown 4:3, whatever its pixels.</summary>
        public int Width => _movie.Width;

        /// <summary>Pixels down.</summary>
        public int Height => _movie.Height;

        /// <summary>Pictures.</summary>
        public int PictureCount => _movie.PictureCount;

        /// <summary>Pictures a second.</summary>
        public int PictureRate => _movie.PictureRate;

        /// <summary>Bytes of a decoded picture: RGBA32, bottom row first.</summary>
        public int PictureBytes => Width * Height * TgqFrameDecoder.PixelBytes;

        /// <summary>Decodes picture <paramref name="index"/>; false when it is damaged, and then <paramref name="rgba"/> is not touched.</summary>
        public bool TryDecode(int index, byte[] rgba)
        {
            try
            {
                _decoder.Decode(_movie.Picture(index), rgba, _name);
                return true;
            }
            catch (OriginalFormatException)
            {
                return false;
            }
        }

        /// <summary>All the sound.</summary>
        /// <exception cref="ContentFormatException">It is damaged.</exception>
        public SoundData DecodeSound()
        {
            try
            {
                return new SoundData(_movie.Voice.Channels, _movie.Voice.Rate, _movie.Voice.Decode());
            }
            catch (OriginalFormatException e)
            {
                throw new ContentFormatException(_name, e.Message, e);
            }
        }
    }
}
