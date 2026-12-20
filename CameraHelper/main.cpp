#include "camera_helper.h"

#include <algorithm>
#include <array>
#include <atomic>
#include <chrono>
#include <condition_variable>
#include <cstdint>
#include <cstring>
#include <iostream>
#include <memory>
#include <mutex>
#include <string>
#include <vector>

#include <sys/mman.h>

#include <libcamera/libcamera.h>

class CameraSession
{
public:
	CameraSession() : cm_(std::make_unique<libcamera::CameraManager>()) {}

	~CameraSession()
	{
		close();
	}

	bool initialize()
	{
		if (initialized_) return true;

		int ret = cm_->start();

		if (ret)
		{
			std::cerr
				<< "Failed to start camera manager: "
				<< std::strerror(-ret)
				<< std::endl;

			return false;
		}

		initialized_ = true;
		return true;
	}

	bool open()
	{
		if (!initialized_ || camera_)
		{
			return false;
		}

		auto cameras = cm_->cameras();

		if (cameras.empty())
		{
			std::cerr << "No cameras found." << std::endl;
			return false;
		}

		camera_ = cameras[0];

		if (camera_->acquire())
		{
			std::cerr << "Failed to acquire camera." << std::endl;
			return false;
		}

		auto config = camera_->generateConfiguration(
				{ libcamera::StreamRole::Raw }
		);

		if (!config || config->empty())
		{
			std::cerr << "Failed to generate configuration." << std::endl;

			camera_->release();
			camera_.reset();

			return false;
		}

		if (config->validate() == libcamera::CameraConfiguration::Invalid)
		{
			std::cerr << "Invalid camera configuration." << std::endl;

			camera_->release();
			camera_.reset();

			return false;
		}

		if (camera_->configure(config.get()) < 0)
		{
			std::cerr << "Failed to configure camera." << std::endl;

			camera_->release();
			camera_.reset();

			return false;
		}

		const auto& streamConfig = config->at(0);

		stream_ = streamConfig.stream();

		width_ = streamConfig.size.width;
		height_ = streamConfig.size.height;
		stride_ = streamConfig.stride;
		pixelFormat_ = streamConfig.pixelFormat.toString();

		std::cout
			<< "Format: " << pixelFormat_
			<< "\nSize: " << width_ << "x" << height_
			<< "\nStride: " << stride_
			<< std::endl;

		allocator_ = std::make_unique<libcamera::FrameBufferAllocator>(camera_);

		if (allocator_->allocate(stream_) < 0)
		{
			std::cerr << "Failed to allocate buffers." << std::endl;

			camera_->release();
			camera_.reset();

			return false;
		}

		if (!mapBuffers())
		{
			allocator_->free(stream_);
			allocator_.reset();

			camera_->release();
			camera_.reset();

			return false;
		}

		camera_->requestCompleted.connect(this, &CameraSession::requestComplete);

		libcamera::ControlList startupControls(camera_->controls());

		startupControls.set(libcamera::controls::AeEnable, false);

		startupControls.set(libcamera::controls::ExposureTimeMode, libcamera::controls::ExposureTimeModeManual);

		startupControls.set(libcamera::controls::ExposureTime, exposureTimeUs_.load());

		const std::array<int64_t, 2> frameDurationLimits{ exposureTimeUs_.load(), exposureTimeUs_.load() };

		startupControls.set(libcamera::controls:: FrameDurationLimits, frameDurationLimits);

		if (camera_->start(&startupControls) < 0)
		{
			std::cerr << "Failed to start camera." << std::endl;

			close();
			return false;
		}

		return true;
	}

	bool captureFrame()
	{
		if (!camera_ || !stream_)
		{
			return false;
		}

		const auto& buffers = allocator_->buffers(stream_);

		if (buffers.empty())
		{
			return false;
		}

		auto* buffer = buffers[nextBuffer_].get();

		nextBuffer_ = (nextBuffer_ + 1) % buffers.size();

		auto request = camera_->createRequest();

		if (!request)
		{
			return false;
		}

		if (request->addBuffer(stream_, buffer) < 0)
		{
			return false;
		}

		int exposureTimeUs = exposureTimeUs_.load();
		request->controls().set(libcamera::controls::ExposureTime, exposureTimeUs);
		const std::array<int64_t, 2> frameDurationLimits{ exposureTimeUs, exposureTimeUs };
		request->controls().set(libcamera::controls::FrameDurationLimits, frameDurationLimits);

		std::cerr << "Capturing frame with exposure time: " << exposureTimeUs << " us" << std::endl;

		{
			std::lock_guard lock(frameMutex_);

			frameCaptured_ = false;
			captureSucceeded_ = false;
		}

		if (camera_->queueRequest(request.get()) < 0)
		{
			return false;
		}

		request.release();

		std::unique_lock lock(frameMutex_);

		if (!frameCondition_.wait_for(
			lock,
			std::chrono::seconds(5),
			[this]
			{
				return frameCaptured_;
			}))
		{
			return false;
		}

		return captureSucceeded_;
	}

	bool setCallback(FrameCallback callback)
	{
		callback_ = callback;
		return true;
	}

	bool setExposureTime(uint16_t exposureTimeUs)
	{
		if (exposureTimeUs == 0) return false;
		exposureTimeUs_.store(exposureTimeUs);
		return true;
	}

	void close()
	{
		if (camera_)
		{
			camera_->stop();

			camera_->requestCompleted.disconnect(this, &CameraSession::requestComplete);

			unmapBuffers();

			if (allocator_ && stream_)
			{
				allocator_->free(stream_);
			}

			allocator_.reset();

			stream_ = nullptr;

			camera_->release();
			camera_.reset();
		}

		if (initialized_)
		{
			cm_->stop();
			initialized_ = false;
		}
	}

private:
	struct MappedPlane
	{
		void* address = nullptr;
		size_t length = 0;
	};

	struct MappedBuffer
	{
		const libcamera::FrameBuffer* buffer =
			nullptr;

		std::vector<MappedPlane> planes;
	};

	bool mapBuffers()
	{
		for (const auto& buffer :
			allocator_->buffers(stream_))
		{
			auto& mapped =
				mappedBuffers_.emplace_back();

			mapped.buffer = buffer.get();

			for (const auto& plane :
				buffer->planes())
			{
				void* address =
					mmap(
						nullptr,
						plane.length,
						PROT_READ,
						MAP_SHARED,
						plane.fd.get(),
						plane.offset);

				if (address == MAP_FAILED)
				{
					unmapBuffers();
					return false;
				}

				mapped.planes.push_back(
					{
						address,
						plane.length
					});
			}
		}

		return true;
	}

	void unmapBuffers()
	{
		for (const auto& mapped :
			mappedBuffers_)
		{
			for (const auto& plane :
				mapped.planes)
			{
				if (plane.address)
				{
					munmap(
						plane.address,
						plane.length);
				}
			}
		}

		mappedBuffers_.clear();
	}

	void requestComplete(
		libcamera::Request* request)
	{
		bool success = false;

		if (request->status() ==
			libcamera::Request::RequestComplete)
		{
			auto it =
				request->buffers()
				.find(stream_);

			if (it != request->buffers().end())
			{
				const auto* buffer =
					it->second;

				auto mapped =
					std::find_if(
						mappedBuffers_.begin(),
						mappedBuffers_.end(),
						[buffer](
							const MappedBuffer& mb)
						{
							return mb.buffer ==
								buffer;
						});

				if (mapped != mappedBuffers_.end() && !mapped->planes.empty())
				{
					const auto& plane = mapped->planes.front();

					const auto& metadata = buffer->metadata().planes()[0];

					if (callback_)
					{
						callback_(
							static_cast<const uint8_t*>(plane.address),
							static_cast<int>(metadata.bytesused),
							static_cast<int>(width_),
							static_cast<int>(height_));
					}

					success = true;
				}
			}
		}

		{
			std::lock_guard lock(frameMutex_);

			captureSucceeded_ = success;
			frameCaptured_ = true;
		}

		frameCondition_.notify_one();

		delete request;
	}

private:
	std::unique_ptr<libcamera::CameraManager> cm_;

	std::shared_ptr<libcamera::Camera> camera_;

	std::unique_ptr<libcamera::FrameBufferAllocator> allocator_;

	libcamera::Stream* stream_ = nullptr;

	std::string pixelFormat_;

	uint32_t width_ = 0;
	uint32_t height_ = 0;
	uint32_t stride_ = 0;

	FrameCallback callback_ = nullptr;

	bool initialized_ = false;

	size_t nextBuffer_ = 0;

	std::mutex frameMutex_;
	std::condition_variable frameCondition_;

	bool frameCaptured_ = false;
	bool captureSucceeded_ = false;

	std::atomic<int> exposureTimeUs_{ 9000 };

	std::vector<MappedBuffer> mappedBuffers_;
};

struct CameraSessionHandle
{
	CameraSession session;
};

extern "C"
{
	CameraSessionHandle*camera_session_create()
	{
		return new CameraSessionHandle();
	}

	void camera_session_destroy(CameraSessionHandle* session)
	{
		delete session;
	}

	int camera_session_initialize(CameraSessionHandle* session)
	{
		return session && session->session.initialize() ? 1 : 0;
	}

	int camera_session_open(CameraSessionHandle* session)
	{
		return session && session->session.open() ? 1 : 0;
	}

	int camera_session_set_callback(CameraSessionHandle* session, FrameCallback callback)
	{
		return session && session->session.setCallback(callback) ? 1 : 0;
	}

	int camera_session_capture_frame(
		CameraSessionHandle* session)
	{
		return session && session->session.captureFrame() ? 1 : 0;
	}

	int camera_session_set_exposure_time(CameraSessionHandle* session, uint16_t exposure_time_us)
	{
		return session && session->session.setExposureTime(exposure_time_us) ? 1 : 0;
	}

	void camera_session_close(CameraSessionHandle* session)
	{
		if (session)
		{
			session->session.close();
		}
	}
}