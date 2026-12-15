import asyncio
import base64
from contextlib import aclosing
import re
import struct
import subprocess
import sys

import aiohttp
import edge_tts
import imageio_ffmpeg


CHAT_SOUNDS = {"ㅋ": "크", "ㅎ": "하", "ㅇ": "응"}
INJOON = "ko-KR-InJoonNeural"
CONNECTION_ERRORS = (TimeoutError, OSError, aiohttp.ClientError, edge_tts.exceptions.EdgeTTSException)


def normalize_chat(line):
    return re.sub(r"[ㅋㅎㅇ]{2,}", lambda match: "".join(
        CHAT_SOUNDS[letter] for letter in match.group()
    ), line)


async def audio_chunks(line, connector):
    speech = edge_tts.Communicate(line, INJOON, rate="+10%", connector=connector)
    async for chunk in speech.stream():
        if chunk["type"] == "audio":
            yield chunk["data"]


async def feed_audio(line, connector, decoder):
    async with aclosing(audio_chunks(line, connector)) as chunks:
        async for data in chunks:
            decoder.stdin.write(data)
            await decoder.stdin.drain()
    decoder.stdin.close()


async def emit_pcm(decoder):
    pending = bytearray()
    chunk_size = 5760  # Start playback after 120 ms of PCM; queue later chunks as they arrive.
    while data := await decoder.stdout.read(8192):
        pending.extend(data)
        if len(pending) >= chunk_size:
            size = len(pending) & ~1
            write_packet(pending[:size], size)
            del pending[:size]
    if pending:
        write_packet(pending, len(pending))


def write_packet(pcm, size):
    sys.stdout.buffer.write(struct.pack("<i", size))
    sys.stdout.buffer.write(pcm)
    sys.stdout.buffer.flush()


async def synthesize_pcm(request, connector):
    line = normalize_chat(base64.b64decode(request.strip(), validate=True).decode("utf-8"))
    decoder = await asyncio.create_subprocess_exec(
        imageio_ffmpeg.get_ffmpeg_exe(),
        "-loglevel", "error", "-probesize", "32", "-analyzeduration", "0",
        "-f", "mp3", "-i", "pipe:0",
        "-f", "s16le", "-ar", "24000", "-ac", "1", "-flush_packets", "1", "pipe:1",
        stdin=subprocess.PIPE,
        stdout=subprocess.PIPE,
        creationflags=subprocess.CREATE_NO_WINDOW,
    )
    feed = asyncio.create_task(feed_audio(line, connector, decoder))
    emit = asyncio.create_task(emit_pcm(decoder))
    try:
        await asyncio.gather(feed, emit)
        if await decoder.wait() != 0:
            raise subprocess.SubprocessError("Audio decoder failed")
    finally:
        feed.cancel()
        emit.cancel()
        if decoder.returncode is None:
            decoder.kill()
        await asyncio.gather(feed, emit, return_exceptions=True)
        await decoder.wait()


async def main():
    async with aiohttp.TCPConnector() as connector:
        for request in sys.stdin.buffer:
            try:
                await asyncio.wait_for(synthesize_pcm(request, connector), timeout=18)
            except (*CONNECTION_ERRORS, ValueError, subprocess.SubprocessError):
                write_packet(b"", -1)
            else:
                write_packet(b"", 0)


if __name__ == "__main__":
    asyncio.run(main())
