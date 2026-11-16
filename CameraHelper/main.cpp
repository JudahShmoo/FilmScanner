#include "camera_helper.h"

#include <iostream>
#include <algorithm>
#include <array>
#include <memory>
#include <cstring>
#include <fstream>
#include <vector>
#include <mutex>
#include <condition_variable>
#include <chrono>
#include <cstdint>
#include <cstdlib>
#include <string>
#include <sys/mman.h>
#include <libcamera/libcamera.h>

class CameraSession {
public:
	CameraSession() : cm_(std::make_unique<libcamera::CameraManager>()) {
	}

	~CameraSession() {
		close();
	}

	bool initialize() {
		int ret = cm_->start();
		if (ret) {
			std::cerr << "Failed to start camera manager: " << std::strerror(-ret) << std::endl;
			return false;
		}
		return true;
	}

	bool open() {
		auto rawCameras = cm_->cameras();
		if (rawCameras.empty()) {
			std::cerr << "No cameras found." << std::endl;
			return false;
		}

		camera_ = rawCameras[0];
		if (camera_->acquire()) {
			std::cerr << "Failed to acquire camera." << std::endl;
			return false;
		}

		auto config = camera_->generateConfiguration({ libcamera::StreamRole::Raw });
		if (!config || config->empty()) {
			std::cerr << "Failed to generate configuration." << std::endl;
			camera_->release();
			return false;
		}

		config->validate();
		if (camera_->configure(config.get()) < 0) {
			std::cerr << "Failed to configure camera." << std::endl;
			camera_->release();
			return false;
		}

		const auto& streamConfig = config->at(0);
		pixelFormat_ = streamConfig.pixelFormat.toString();
		width_ = streamConfig.size.width;
		height_ = streamConfig.size.height;
		stride_ = streamConfig.stride;

		std::cout << "Raw stream format: " << pixelFormat_ << std::endl;
		std::cout << "Raw stream size: " << streamConfig.size.toString() << std::endl;
		std::cout << "Raw stream stride: " << stride_ << std::endl;

		allocator_ = std::make_unique<libcamera::FrameBufferAllocator>(camera_);
		stream_ = config->at(0).stream();
		if (allocator_->allocate(stream_) < 0) {
			std::cerr << "Failed to allocate frame buffers." << std::endl;
			camera_->release();
			return false;
		}

		if (!mapBuffers()) {
			allocator_->free(stream_);
			allocator_.reset();
			camera_->release();
			camera_.reset();
			return false;
		}

		// Connect using the object pointer and member function
		camera_->requestCompleted.connect(this, &CameraSession::requestComplete);

		libcamera::ControlList startupControls(camera_->controls());
		startupControls.set(libcamera::controls::AeEnable, false);
		startupControls.set(libcamera::controls::ExposureTimeMode,
							libcamera::controls::ExposureTimeModeManual);
		startupControls.set(libcamera::controls::ExposureTime, exposureTimeUs_);
		const std::array<int64_t, 2> startupFrameDurationLimits{
			exposureTimeUs_, exposureTimeUs_ };
		startupControls.set(libcamera::controls::FrameDurationLimits,
							startupFrameDurationLimits);

		if (camera_->start(&startupControls) < 0) {
			std::cerr << "Failed to start camera." << std::endl;
			close();
			return false;
		}

		std::cout << "Camera opened and ready for continuous capture." << std::endl;
		return true;
	}

	bool captureFrame() {
		const auto& buffers = allocator_->buffers(stream_);
		if (buffers.empty()) {
			std::cerr << "No frame buffers are available." << std::endl;
			return false;
		}

		std::unique_ptr<libcamera::Request> request = camera_->createRequest();
		if (!request || request->addBuffer(stream_, buffers[0].get()) < 0) {
			std::cerr << "Failed to create request for frame " << frameCount_ << std::endl;
			return false;
		}

		request->controls().set(libcamera::controls::AeEnable, false);
		request->controls().set(libcamera::controls::ExposureTimeMode,
								libcamera::controls::ExposureTimeModeManual);
		request->controls().set(libcamera::controls::ExposureTime, exposureTimeUs_);
		const std::array<int64_t, 2> frameDurationLimits{
			exposureTimeUs_, exposureTimeUs_ };
		request->controls().set(libcamera::controls::FrameDurationLimits,
								frameDurationLimits);

		{
			std::lock_guard<std::mutex> lock(frameMutex_);
			frameCaptured_ = false;
			captureSucceeded_ = false;
		}

		if (camera_->queueRequest(request.get()) < 0) {
			std::cerr << "Failed to queue request for frame " << frameCount_ << std::endl;
			return false;
		}
		request.release();

		std::unique_lock<std::mutex> lock(frameMutex_);
		if (!frameCondition_.wait_for(lock, std::chrono::seconds(3),
									  [this] { return frameCaptured_; })) {
			std::cerr << "Timeout waiting for frame " << frameCount_ << std::endl;
			return false;
		}

		if (!captureSucceeded_) {
			return false;
		}

		std::cout << "Successfully captured frame #" << frameCount_ << std::endl;
		frameCount_++;
		return true;
	}

	int getFrameCount() const {
		std::lock_guard<std::mutex> lock(frameMutex_);
		return frameCount_;
	}

	void endFile() {
		std::lock_guard<std::mutex> lock(frameMutex_);
		endFileUnlocked();
	}

	void close() {
		endFile();

		if (camera_) {
			camera_->stop();
			camera_->requestCompleted.disconnect(this, &CameraSession::requestComplete);

			unmapBuffers();
			if (allocator_ && stream_) {
				allocator_->free(stream_);
			}
			allocator_.reset();
			stream_ = nullptr;
			camera_->release();
			camera_.reset();
		}

		if (cm_) {
			cm_->stop();
			cm_.reset();
		}
	}

private:
	struct MappedPlane {
		void* address = nullptr;
		std::size_t length = 0;
	};

	struct MappedBuffer {
		const libcamera::FrameBuffer* buffer = nullptr;
		std::vector<MappedPlane> planes;
	};

	bool mapBuffers() {
		for (const auto& buffer : allocator_->buffers(stream_)) {
			MappedBuffer& mappedBuffer = mappedBuffers_.emplace_back();
			mappedBuffer.buffer = buffer.get();

			for (const auto& plane : buffer->planes()) {
				void* address = mmap(nullptr, plane.length, PROT_READ, MAP_SHARED,
									plane.fd.get(), plane.offset);
				if (address == MAP_FAILED) {
					std::cerr << "Failed to map a raw frame buffer plane." << std::endl;
					unmapBuffers();
					return false;
				}
				mappedBuffer.planes.push_back({ address, plane.length });
			}
		}
		return true;
	}

	void unmapBuffers() {
		for (const MappedBuffer& mappedBuffer : mappedBuffers_) {
			for (const MappedPlane& plane : mappedBuffer.planes) {
				if (plane.address != nullptr) {
					munmap(plane.address, plane.length);
				}
			}
		}
		mappedBuffers_.clear();
	}

	void endFileUnlocked() {
		if (outputFile_.is_open()) {
			outputFile_.close();
		}
		outputFile_.clear();
		outputChunkIndex_ = -1;
	}

	bool saveRawFrame(libcamera::Request* request) {
		auto bufferIt = request->buffers().find(stream_);
		if (bufferIt == request->buffers().end()) {
			std::cerr << "Completed request did not contain the raw stream buffer." << std::endl;
			return false;
		}

		const int chunkIndex = frameCount_ / 100;
		if (!outputFile_.is_open() || outputChunkIndex_ != chunkIndex) {
			endFileUnlocked();

			const std::string chunkFilename = "raw_chunk_" + std::to_string(chunkIndex) + ".bin";
			outputFile_.open(chunkFilename, std::ios::binary | std::ios::app);
			if (!outputFile_) {
				std::cerr << "Failed to open " << chunkFilename << " for writing." << std::endl;
				return false;
			}
			outputChunkIndex_ = chunkIndex;
		}

		const auto* buffer = bufferIt->second;
		auto mappedBufferIt = std::find_if(mappedBuffers_.begin(), mappedBuffers_.end(),
			[buffer](const MappedBuffer& mappedBuffer) {
				return mappedBuffer.buffer == buffer;
			});
		if (mappedBufferIt == mappedBuffers_.end()) {
			std::cerr << "Completed request buffer was not mapped." << std::endl;
			return false;
		}

		for (const MappedPlane& plane : mappedBufferIt->planes) {
			const auto* bytes = static_cast<const std::uint8_t*>(plane.address);
			outputFile_.write(reinterpret_cast<const char*>(bytes), plane.length);
		}

		return static_cast<bool>(outputFile_);
	}

	void requestComplete(libcamera::Request* request) {
		{
			std::lock_guard<std::mutex> lock(frameMutex_);
			if (request->status() == libcamera::Request::RequestComplete) {
				const auto exposureTime = request->metadata().get(libcamera::controls::ExposureTime);
				if (!exposureTime) {
					std::cerr << "Camera did not report the applied exposure time." << std::endl;
				} else if (std::llabs(*exposureTime - exposureTimeUs_) > exposureToleranceUs_) {
					std::cerr << "Camera applied an exposure of " << *exposureTime
							  << " us instead of the requested " << exposureTimeUs_ << " us."
							  << std::endl;
				} else {
					captureSucceeded_ = saveRawFrame(request);
				}
			}
			frameCaptured_ = true;
		}
		frameCondition_.notify_one();
	}

	std::unique_ptr<libcamera::CameraManager> cm_;
	std::shared_ptr<libcamera::Camera> camera_;
	std::unique_ptr<libcamera::FrameBufferAllocator> allocator_;
	libcamera::Stream* stream_ = nullptr;

	std::string pixelFormat_;
	std::uint32_t width_ = 0;
	std::uint32_t height_ = 0;
	std::uint32_t stride_ = 0;

	mutable std::mutex frameMutex_;
	std::condition_variable frameCondition_;
	bool frameCaptured_ = false;
	bool captureSucceeded_ = false;
	int frameCount_ = 0;
	static constexpr int exposureTimeUs_ = 9000;
	static constexpr int exposureToleranceUs_ = 100;
	std::vector<MappedBuffer> mappedBuffers_;
	std::ofstream outputFile_;
	int outputChunkIndex_ = -1;
};

struct CameraSessionHandle {
	CameraSession session;
};

CameraSessionHandle* camera_session_create() {
	return new CameraSessionHandle();
}

void camera_session_destroy(CameraSessionHandle* session) {
	delete session;
}

int camera_session_initialize(CameraSessionHandle* session) {
	return session != nullptr && session->session.initialize() ? 1 : 0;
}

int camera_session_open(CameraSessionHandle* session) {
	return session != nullptr && session->session.open() ? 1 : 0;
}

int camera_session_capture_frame(CameraSessionHandle* session) {
	return session != nullptr && session->session.captureFrame() ? 1 : 0;
}

int camera_session_get_frame_count(CameraSessionHandle* session) {
	return session != nullptr ? session->session.getFrameCount() : 0;
}

void camera_session_end_file(CameraSessionHandle* session) {
	if (session != nullptr) {
		session->session.endFile();
	}
}

void camera_session_close(CameraSessionHandle* session) {
	if (session != nullptr) {
		session->session.close();
	}
}
