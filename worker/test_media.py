import unittest
from media import validate


class MediaTests(unittest.TestCase):
    def test_missing(self):
        self.assertEqual(len(validate({})), 6)

    def test_profile(self):
        data = {"format": {"duration": "75", "format_name": "mov,mp4"},
                "streams": [{"codec_type": "audio", "codec_name": "aac"},
                            {"codec_type": "video", "width": 1080, "height": 1920,
                             "avg_frame_rate": "30/1", "codec_name": "h264"}]}
        self.assertEqual(validate(data), [])
        data["streams"][1]["width"] = 720
        self.assertEqual(validate(data), ["1080x1920"])
