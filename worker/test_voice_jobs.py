from pathlib import Path
import tempfile
import unittest
from unittest.mock import patch

import voice_jobs as jobs


class VoiceJobsTests(unittest.TestCase):
    def setUp(self):
        self.payload={"plan":{"review":{"confirmed":True},"version":1,"scenes":[
            {"template":"score","role":"placar","narration":"Um a zero."}]},"options":{}}

    def test_concurrent_requests(self):
        with tempfile.TemporaryDirectory() as folder, patch.object(jobs,"ROOT",Path(folder)), \
                patch.object(jobs,"_running",None), patch.object(jobs.threading,"Thread") as thread:
            code, data=jobs.start(self.payload)
            self.assertEqual(code,202)
            self.assertEqual(jobs.start(self.payload)[1],data)
            thread.assert_called_once()
            self.payload["options"]={"speed":1.2}
            self.assertEqual(jobs.start(self.payload)[0],429)

    def test_failure_then_retry(self):
        with tempfile.TemporaryDirectory() as folder, patch.object(jobs,"ROOT",Path(folder)), \
                patch.object(jobs,"_running",None), patch.object(jobs.subprocess,"run",side_effect=OSError()):
            job=jobs.identify(self.payload)
            jobs.run(job,self.payload)
            self.assertEqual(jobs.status(job)[1]["state"],"failed")
            with patch.object(jobs.threading,"Thread"):
                self.assertEqual(jobs.start(self.payload)[0],202)

    def test_constrained_paths(self):
        self.assertIsNone(jobs.ROUTE.fullmatch("/v1/voice/../../secret"))
        self.assertIsNone(jobs.ROUTE.fullmatch("/v1/voice/"+"a"*64+"/other"))
