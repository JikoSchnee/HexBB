FROM python:3.11-slim
RUN pip install --no-cache-dir aiohttp==3.14.5
COPY signaling.py /app/signaling.py
USER 65534:65534
CMD ["python", "-B", "/app/signaling.py"]
