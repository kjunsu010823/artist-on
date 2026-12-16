package com.musictycoon.ops;

import java.io.IOException;

import jakarta.servlet.ServletOutputStream;
import jakarta.servlet.WriteListener;
import jakarta.servlet.http.HttpServletResponse;
import jakarta.servlet.http.HttpServletResponseWrapper;

/** Counts the bytes of an answer's body on their way out, before any compression. */
final class ByteCounter extends HttpServletResponseWrapper {
    private Counting stream;

    ByteCounter(HttpServletResponse response) {
        super(response);
    }

    long bytes() {
        return stream == null ? 0 : stream.count;
    }

    /** JSON goes through the stream. Text through getWriter() is not used by the player API, so it is not counted. */
    @Override
    public ServletOutputStream getOutputStream() throws IOException {
        if (stream == null) stream = new Counting(super.getOutputStream());
        return stream;
    }

    private static final class Counting extends ServletOutputStream {
        private final ServletOutputStream out;
        private long count;

        Counting(ServletOutputStream out) {
            this.out = out;
        }

        @Override
        public void write(int b) throws IOException {
            out.write(b);
            count++;
        }

        @Override
        public void write(byte[] bytes, int offset, int length) throws IOException {
            out.write(bytes, offset, length);
            count += length;
        }

        @Override
        public void flush() throws IOException {
            out.flush();
        }

        @Override
        public void close() throws IOException {
            out.close();
        }

        @Override
        public boolean isReady() {
            return out.isReady();
        }

        @Override
        public void setWriteListener(WriteListener listener) {
            out.setWriteListener(listener);
        }
    }
}
